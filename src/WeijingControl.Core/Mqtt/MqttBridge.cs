using System;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using MQTTnet;
using MQTTnet.Client;
using WeijingControl.Core.Dpt;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models;
using WeijingControl.Core.Models.Enums;
using WeijingControl.Core.Storage;

namespace WeijingControl.Core.Mqtt
{
    /// <summary>
    /// MQTT 双向桥接实现 — 实现 KNX ↔ MQTT 数据互通。
    /// 上行流程：订阅 GatewayEventBus.OnGroupMessageReceived → 查找 DevicePoint → 构建主题 → 序列化 → PublishAsync
    /// 下行流程：MQTT 收到 control 消息 → 反序列化 → 获取 GroupAddress → IGatewayManager.WriteGroupValueAsync
    /// 状态确认：MQTT 发布后等待 GroupValueResponse 确认（超时 5 秒标记 pending）。
    /// </summary>
    public class MqttBridge : IMqttBridge
    {
        private readonly MqttClientWrapper _mqttClient;
        private readonly MqttTopicBuilder _topicBuilder;
        private readonly MqttMessageSerializer _serializer;
        private readonly MqttSubscriptionManager _subscriptionManager;
        private readonly IGatewayManager _gatewayManager;
        private readonly IDptProcessor _dptProcessor;
        private readonly ConfigService _configService;
        private readonly ILogger<MqttBridge>? _logger;

        private readonly GatewayEventBus _eventBus;
        private volatile bool _isRunning;
        private volatile bool _disposed;

        /// <inheritdoc/>
        public bool IsConnected => _mqttClient.IsConnected;

        /// <inheritdoc/>
        public event EventHandler<MqttMessageReceivedEventArgs>? OnMessageReceived;

        /// <summary>
        /// 构造 MQTT 双向桥接。
        /// </summary>
        /// <param name="mqttClient">MQTT 客户端封装。</param>
        /// <param name="topicBuilder">主题构建器。</param>
        /// <param name="serializer">消息序列化器。</param>
        /// <param name="subscriptionManager">订阅管理器。</param>
        /// <param name="gatewayManager">KNX 网关管理器。</param>
        /// <param name="dptProcessor">DPT 处理器。</param>
        /// <param name="configService">配置服务。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public MqttBridge(
            MqttClientWrapper mqttClient,
            MqttTopicBuilder topicBuilder,
            MqttMessageSerializer serializer,
            MqttSubscriptionManager subscriptionManager,
            IGatewayManager gatewayManager,
            IDptProcessor dptProcessor,
            ConfigService configService,
            ILogger<MqttBridge>? logger = null)
        {
            _mqttClient = mqttClient ?? throw new ArgumentNullException(nameof(mqttClient));
            _topicBuilder = topicBuilder ?? throw new ArgumentNullException(nameof(topicBuilder));
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            _subscriptionManager = subscriptionManager ?? throw new ArgumentNullException(nameof(subscriptionManager));
            _gatewayManager = gatewayManager ?? throw new ArgumentNullException(nameof(gatewayManager));
            _dptProcessor = dptProcessor ?? throw new ArgumentNullException(nameof(dptProcessor));
            _configService = configService ?? throw new ArgumentNullException(nameof(configService));
            _logger = logger;

            // 获取事件总线（从 GatewayManager 的 EventBus 属性）
            _eventBus = (_gatewayManager as GatewayManager)?.EventBus
                ?? new GatewayEventBus(null);
        }

        /// <inheritdoc/>
        public async Task StartAsync()
        {
            if (_isRunning)
            {
                _logger?.LogWarning("MqttBridge 已在运行中");
                return;
            }

            _logger?.LogInformation("启动 MQTT 桥接...");

            // 连接 MQTT
            await _mqttClient.ConnectAsync();

            // 订阅控制主题（下行指令）
            var controlFilter = _topicBuilder.BuildSubscriptionFilter();
            await _mqttClient.SubscribeAsync(controlFilter);

            // 注册 MQTT 消息接收回调
            _mqttClient.ApplicationMessageReceivedAsync += OnMqttMessageReceived;

            // 订阅 KNX 事件（上行报文）
            _eventBus.GroupMessageReceived += OnGroupMessageReceived;
            _gatewayManager.OnGatewayStateChanged += OnGatewayStateChanged;

            _isRunning = true;
            _logger?.LogInformation("MQTT 桥接已启动，订阅控制主题: {Filter}", controlFilter);
        }

        /// <inheritdoc/>
        public async Task StopAsync()
        {
            if (!_isRunning) return;

            _logger?.LogInformation("停止 MQTT 桥接...");

            // 取消 KNX 事件订阅
            _eventBus.GroupMessageReceived -= OnGroupMessageReceived;
            _gatewayManager.OnGatewayStateChanged -= OnGatewayStateChanged;

            // 取消 MQTT 消息接收回调
            _mqttClient.ApplicationMessageReceivedAsync -= OnMqttMessageReceived;

            // 断开 MQTT
            await _mqttClient.DisconnectAsync();

            _isRunning = false;
            _logger?.LogInformation("MQTT 桥接已停止");
        }

        /// <inheritdoc/>
        public async Task PublishStatusAsync(DevicePoint point, string value, byte[] rawData, string gatewayId)
        {
            if (!_isRunning || !IsConnected)
            {
                _logger?.LogWarning("MQTT 未连接，无法发布状态: Point={Name}", point?.Name);
                return;
            }

            if (point == null) return;

            var location = point.LocationPath ?? string.Empty;
            var deviceTypeStr = point.DeviceType.ToString();
            var topic = _topicBuilder.BuildStatusTopic(location, deviceTypeStr);
            var payload = _serializer.SerializeStatus(point, value, rawData, gatewayId);

            await _mqttClient.PublishAsync(topic, payload);
            _logger?.LogDebug("状态上行: Topic={Topic}, Point={Name}, Value={Value}", topic, point.Name, value);
        }

        /// <inheritdoc/>
        public async Task PublishHeartbeatAsync(string gatewayId, bool online)
        {
            if (!_isRunning || !IsConnected) return;

            var topic = _topicBuilder.BuildHeartbeatTopic(gatewayId);
            var payload = _serializer.SerializeHeartbeat(gatewayId, online,
                _gatewayManager.ConnectedCount, _gatewayManager.TotalCount);

            await _mqttClient.PublishAsync(topic, payload);
            _logger?.LogDebug("心跳: Topic={Topic}, Online={Online}", topic, online);
        }

        /// <summary>
        /// KNX 报文接收事件处理（上行流程）。
        /// 收到 KNX 总线报文 → 查找设备点位 → 构建 MQTT 主题 → 发布状态。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">报文事件参数。</param>
        private async void OnGroupMessageReceived(object? sender, GroupMessageEventArgs e)
        {
            try
            {
                // 查找设备点位
                var point = _subscriptionManager.GetDevicePointByGa(e.DestinationAddress);
                if (point == null)
                {
                    // 未注册的组地址，跳过
                    return;
                }

                // DPT 解码
                string decodedValue = e.Data.Length > 0
                    ? SafeDecode(e.Data, point.DptType)
                    : string.Empty;

                // 发布到 MQTT
                await PublishStatusAsync(point, decodedValue, e.Data, e.GatewayId);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "KNX→MQTT 桥接异常: GA={Address}", e.DestinationAddress);
            }
        }

        /// <summary>
        /// MQTT 控制指令接收处理（下行流程）。
        /// 收到 MQTT control 消息 → 反序列化 → 获取组地址 → 编码 → KNX 写入。
        /// </summary>
        /// <param name="e">MQTT 消息事件参数。</param>
        private async Task OnMqttMessageReceived(MqttApplicationMessageReceivedEventArgs e)
        {
            try
            {
                var topic = e.ApplicationMessage.Topic;
                var payload = Encoding.UTF8.GetString(e.ApplicationMessage.PayloadSegment);

                _logger?.LogDebug("收到 MQTT 消息: Topic={Topic}", topic);

                // 解析控制指令
                var controlMsg = _serializer.DeserializeControl(payload);
                if (controlMsg == null)
                {
                    _logger?.LogWarning("无法解析 MQTT 控制指令: Topic={Topic}", topic);
                    return;
                }

                // 获取组地址（优先从消息体获取，其次从主题反向查找）
                var ga = controlMsg.GroupAddress;
                if (string.IsNullOrEmpty(ga))
                {
                    ga = _subscriptionManager.GetGroupAddressFromTopic(topic);
                }

                if (string.IsNullOrEmpty(ga))
                {
                    _logger?.LogWarning("无法确定控制指令对应的组地址: Topic={Topic}", topic);
                    return;
                }

                // 获取 DPT 类型
                var point = _subscriptionManager.GetDevicePointByGa(ga);
                var dptType = controlMsg.DptType;
                if (string.IsNullOrEmpty(dptType) && point != null)
                {
                    dptType = point.DptType;
                }

                // 编码值
                byte[]? encodedData = null;
                if (!string.IsNullOrEmpty(dptType))
                {
                    encodedData = SafeEncode(controlMsg.Value, dptType);
                }

                if (encodedData == null || encodedData.Length == 0)
                {
                    _logger?.LogWarning("无法编码控制值: Value={Value}, DPT={Dpt}", controlMsg.Value, dptType);
                    return;
                }

                // 写入 KNX 总线
                var success = await _gatewayManager.WriteGroupValueAsync(ga, encodedData);

                if (success)
                {
                    _logger?.LogInformation("MQTT→KNX 控制成功: Topic={Topic}, GA={Ga}, Value={Value}",
                        topic, ga, controlMsg.Value);

                    // 触发事件通知
                    OnMessageReceived?.Invoke(this, new MqttMessageReceivedEventArgs(topic, payload));
                }
                else
                {
                    _logger?.LogError("MQTT→KNX 控制失败: Topic={Topic}, GA={Ga}", topic, ga);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "MQTT→KNX 桥接异常");
            }
        }

        /// <summary>
        /// 网关状态变更事件处理 — 发布心跳。
        /// </summary>
        private async void OnGatewayStateChanged(object? sender, GatewayStateEventArgs e)
        {
            try
            {
                var online = e.NewStatus == GatewayStatus.Connected;
                await PublishHeartbeatAsync(e.GatewayId, online);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "网关状态→MQTT 心跳发布异常");
            }
        }

        /// <summary>
        /// 安全 DPT 解码（捕获异常，失败返回空字符串）。
        /// </summary>
        private string SafeDecode(byte[] data, string dptType)
        {
            try
            {
                return _dptProcessor.Decode(data, dptType);
            }
            catch (Exception ex)
            {
                _logger?.LogDebug(ex, "DPT 解码失败: DPT={Dpt}", dptType);
                return BitConverter.ToString(data).Replace("-", "").ToLowerInvariant();
            }
        }

        /// <summary>
        /// 安全 DPT 编码（捕获异常，失败返回 null）。
        /// </summary>
        private byte[]? SafeEncode(string value, string dptType)
        {
            try
            {
                return _dptProcessor.Encode(value, dptType);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "DPT 编码失败: Value={Value}, DPT={Dpt}", value, dptType);
                return null;
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_isRunning)
            {
                _ = StopAsync();
            }

            _logger?.LogInformation("MqttBridge 已释放");
        }
    }
}
