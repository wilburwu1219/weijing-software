using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Protocol;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Mqtt
{
    /// <summary>
    /// MQTTnet 客户端封装 — 管理 MQTT 连接、发布、订阅和自动重连。
    /// 使用指数退避策略重连（5s → 10s → 20s → ... → 300s 上限）。
    /// 支持 TLS 加密传输和 QoS 等级配置。
    /// </summary>
    public class MqttClientWrapper : IDisposable
    {
        private readonly MqttConfig _config;
        private readonly ILogger<MqttClientWrapper>? _logger;
        private IMqttClient? _client;
        private readonly MqttFactory _factory = new();
        private readonly object _connectionLock = new();

        private int _reconnectAttempt;
        private bool _shouldReconnect;
        private bool _disposed;

        /// <summary>
        /// MQTT 消息接收事件。
        /// </summary>
        public event Func<MqttApplicationMessageReceivedEventArgs, Task>? ApplicationMessageReceivedAsync;

        /// <summary>
        /// 连接状态变更事件。
        /// </summary>
        public event EventHandler<bool>? ConnectionChanged;

        /// <summary>是否已连接</summary>
        public bool IsConnected => _client?.IsConnected ?? false;

        /// <summary>
        /// 构造 MQTT 客户端封装。
        /// </summary>
        /// <param name="config">MQTT 配置。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public MqttClientWrapper(MqttConfig config, ILogger<MqttClientWrapper>? logger = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _logger = logger;
        }

        /// <summary>
        /// 异步连接 MQTT Broker。
        /// 使用 MqttClientOptionsBuilder 构建连接选项，支持 TLS 和认证。
        /// </summary>
        /// <returns>连接任务。</returns>
        public async Task ConnectAsync()
        {
            lock (_connectionLock)
            {
                _client?.Dispose();
                _client = _factory.CreateMqttClient();
            }

            // 构建连接选项
            var optionsBuilder = new MqttClientOptionsBuilder()
                .WithClientId(_config.ClientId)
                .WithTcpServer(_config.BrokerHost, _config.GetEffectivePort())
                .WithTimeout(TimeSpan.FromSeconds(10));

            // 认证
            if (!string.IsNullOrEmpty(_config.Username))
            {
                optionsBuilder.WithCredentials(_config.Username, _config.Password);
            }

            // TLS
            if (_config.TlsEnabled)
            {
                optionsBuilder.WithTlsOptions(tls => tls.UseTls());
            }

            // 保活
            optionsBuilder.WithKeepAlivePeriod(TimeSpan.FromSeconds(30));

            var options = optionsBuilder.Build();

            // 消息接收事件
            _client.ApplicationMessageReceivedAsync += OnMessageReceived;

            // 断线事件
            _client.DisconnectedAsync += OnDisconnected;

            try
            {
                _logger?.LogInformation("连接 MQTT Broker: {Host}:{Port}",
                    _config.BrokerHost, _config.GetEffectivePort());

                var result = await _client.ConnectAsync(options);

                if (result.ResultCode == MqttClientConnectResultCode.Success)
                {
                    _reconnectAttempt = 0;
                    _shouldReconnect = _config.AutoReconnect;
                    ConnectionChanged?.Invoke(this, true);
                    _logger?.LogInformation("MQTT 连接成功: ClientId={ClientId}", _config.ClientId);
                }
                else
                {
                    _logger?.LogError("MQTT 连接失败: {Code} - {Reason}",
                        result.ResultCode, result.ReasonString);
                    throw new InvalidOperationException($"MQTT 连接失败: {result.ResultCode}");
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "MQTT 连接异常: {Host}:{Port}", _config.BrokerHost, _config.GetEffectivePort());
                ConnectionChanged?.Invoke(this, false);

                if (_config.AutoReconnect)
                {
                    _shouldReconnect = true;
                    _ = Task.Run(ReconnectLoopAsync);
                }

                throw;
            }
        }

        /// <summary>
        /// 异步断开 MQTT 连接。
        /// </summary>
        /// <returns>断开任务。</returns>
        public async Task DisconnectAsync()
        {
            _shouldReconnect = false;

            if (_client != null && _client.IsConnected)
            {
                try
                {
                    // 发送断开包
                    await _client.DisconnectAsync();
                    _logger?.LogInformation("MQTT 已断开连接");
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "MQTT 断开连接异常");
                }
            }

            ConnectionChanged?.Invoke(this, false);
        }

        /// <summary>
        /// 异步发布 MQTT 消息。
        /// </summary>
        /// <param name="topic">主题。</param>
        /// <param name="payload">消息负载字符串。</param>
        /// <param name="qos">QoS 等级（默认使用配置值）。</param>
        /// <returns>发布任务。</returns>
        public async Task PublishAsync(string topic, string payload, MqttQualityOfServiceLevel? qos = null)
        {
            if (!IsConnected)
            {
                _logger?.LogWarning("MQTT 未连接，无法发布消息: Topic={Topic}", topic);
                return;
            }

            var effectiveQos = qos ?? MapQosLevel(_config.QosLevel);

            var messageBuilder = _factory.CreateApplicationMessageBuilder()
                .WithTopic(topic)
                .WithPayload(payload)
                .WithQualityOfServiceLevel(effectiveQos)
                .WithRetainFlag(false);

            var message = messageBuilder.Build();

            try
            {
                await _client!.PublishAsync(message);
                _logger?.LogDebug("MQTT 发布: Topic={Topic}, QoS={Qos}, PayloadLen={Len}",
                    topic, effectiveQos, payload.Length);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "MQTT 发布失败: Topic={Topic}", topic);
            }
        }

        /// <summary>
        /// 异步订阅主题。
        /// </summary>
        /// <param name="topicFilter">主题过滤器（支持通配符 + 和 #）。</param>
        /// <returns>订阅任务。</returns>
        public async Task SubscribeAsync(string topicFilter)
        {
            if (!IsConnected) return;

            var subscribeOptions = _factory.CreateSubscribeOptionsBuilder()
                .WithTopicFilter(f => f.WithTopic(topicFilter)
                    .WithQualityOfServiceLevel(MapQosLevel(_config.QosLevel)))
                .Build();

            await _client!.SubscribeAsync(subscribeOptions);
            _logger?.LogInformation("MQTT 订阅: {Filter}", topicFilter);
        }

        /// <summary>
        /// 异步取消订阅主题。
        /// </summary>
        /// <param name="topicFilter">主题过滤器。</param>
        /// <returns>取消订阅任务。</returns>
        public async Task UnsubscribeAsync(string topicFilter)
        {
            if (!IsConnected) return;

            var unsubscribeOptions = _factory.CreateUnsubscribeOptionsBuilder()
                .WithTopicFilter(topicFilter)
                .Build();

            await _client!.UnsubscribeAsync(unsubscribeOptions);
            _logger?.LogInformation("MQTT 取消订阅: {Filter}", topicFilter);
        }

        /// <summary>
        /// 消息接收事件处理。
        /// </summary>
        private Task OnMessageReceived(MqttApplicationMessageReceivedEventArgs e)
        {
            _logger?.LogDebug("MQTT 收到消息: Topic={Topic}", e.ApplicationMessage.Topic);

            if (ApplicationMessageReceivedAsync != null)
            {
                return ApplicationMessageReceivedAsync(e);
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// 断线事件处理 — 触发自动重连。
        /// </summary>
        private Task OnDisconnected(MqttClientDisconnectedEventArgs e)
        {
            _logger?.LogWarning("MQTT 连接断开: Reason={Reason}", e.Reason);
            ConnectionChanged?.Invoke(this, false);

            if (_shouldReconnect)
            {
                _ = Task.Run(ReconnectLoopAsync);
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// 指数退避重连循环（5s → 10s → 20s → ... → 300s 上限）。
        /// </summary>
        private async Task ReconnectLoopAsync()
        {
            while (_shouldReconnect && !_disposed)
            {
                _reconnectAttempt++;
                var delay = Math.Min(_config.ReconnectInterval * Math.Pow(2, _reconnectAttempt - 1), 300);
                var delayMs = (int)(delay * 1000);

                _logger?.LogInformation("MQTT 第 {Attempt} 次重连，等待 {Delay}s",
                    _reconnectAttempt, delay);

                await Task.Delay(delayMs);

                if (!_shouldReconnect || _disposed) break;

                try
                {
                    if (_client != null)
                    {
                        var options = BuildReconnectOptions();
                        var result = await _client.ConnectAsync(options);

                        if (result.ResultCode == MqttClientConnectResultCode.Success)
                        {
                            _reconnectAttempt = 0;
                            ConnectionChanged?.Invoke(this, true);
                            _logger?.LogInformation("MQTT 重连成功");
                            return;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "MQTT 第 {Attempt} 次重连失败", _reconnectAttempt);
                }
            }
        }

        /// <summary>
        /// 构建重连选项。
        /// </summary>
        /// <returns>MqttClientOptions。</returns>
        private MqttClientOptions BuildReconnectOptions()
        {
            var optionsBuilder = new MqttClientOptionsBuilder()
                .WithClientId(_config.ClientId)
                .WithTcpServer(_config.BrokerHost, _config.GetEffectivePort());

            if (!string.IsNullOrEmpty(_config.Username))
            {
                optionsBuilder.WithCredentials(_config.Username, _config.Password);
            }

            if (_config.TlsEnabled)
            {
                optionsBuilder.WithTlsOptions(tls => tls.UseTls());
            }

            return optionsBuilder.Build();
        }

        /// <summary>
        /// 将配置中的 QoS 等级映射为 MQTTnet 枚举。
        /// </summary>
        /// <param name="qosLevel">配置 QoS 等级（0/1/2）。</param>
        /// <returns>MQTTnet QoS 枚举。</returns>
        private static MqttQualityOfServiceLevel MapQosLevel(int qosLevel)
        {
            return qosLevel switch
            {
                0 => MqttQualityOfServiceLevel.AtMostOnce,
                1 => MqttQualityOfServiceLevel.AtLeastOnce,
                2 => MqttQualityOfServiceLevel.ExactlyOnce,
                _ => MqttQualityOfServiceLevel.AtLeastOnce
            };
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _shouldReconnect = false;

            try
            {
                _client?.Dispose();
            }
            catch { /* 忽略销毁异常 */ }

            _logger?.LogInformation("MqttClientWrapper 已释放");
        }
    }

    /// <summary>
    /// MqttConfig 扩展方法 — 提供有效端口计算。
    /// </summary>
    public static class MqttConfigExtensions
    {
        /// <summary>
        /// 获取有效 MQTT 端口。
        /// TLS 启用时返回 TlsPort，否则返回 BrokerPort。
        /// </summary>
        /// <param name="config">MQTT 配置。</param>
        /// <returns>有效端口号。</returns>
        public static int GetEffectivePort(this MqttConfig config)
        {
            return config.TlsEnabled ? config.TlsPort : config.BrokerPort;
        }
    }
}
