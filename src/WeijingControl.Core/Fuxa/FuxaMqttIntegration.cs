using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models;
using WeijingControl.Core.Mqtt;
using WeijingControl.Core.Storage;

namespace WeijingControl.Core.Fuxa
{
    /// <summary>
    /// FUXA MQTT 集成适配器 — 当 FuxaConfig.UseMqtt=true 时，通过 MQTT 桥接实现 FUXA Tag 双向同步。
    /// 
    /// 双向数据流：
    /// 1. 上行（KNX → FUXA）：GatewayEventBus → IMqttBridge 上行状态 → FUXA 订阅 MQTT 主题获取实时值
    /// 2. 下行（FUXA → KNX）：FUXA 发送控制指令到 MQTT → IMqttBridge 下行控制 → IGatewayManager 写入 KNX 总线
    /// 
    /// FUXA 的 MQTT 主题映射到 weijing 主题规范：
    /// {prefix}/{location}/{device_type}/status — 设备状态上行
    /// {prefix}/{location}/{device_type}/control — 控制指令下行
    /// 
    /// 本适配器复用已注册的 IMqttBridge 实例，不创建额外的 MQTT 连接。
    /// </summary>
    public class FuxaMqttIntegration : IDisposable
    {
        private readonly IFuxaConnector _fuxaConnector;
        private readonly IMqttBridge _mqttBridge;
        private readonly ConfigService _configService;
        private readonly GatewayEventBus _eventBus;
        private readonly ILogger<FuxaMqttIntegration>? _logger;

        private bool _isRunning;
        private bool _mqttMode;
        private volatile bool _disposed;

        /// <summary>是否正在运行</summary>
        public bool IsRunning => _isRunning;

        /// <summary>是否使用 MQTT 模式</summary>
        public bool IsMqttMode => _mqttMode;

        /// <summary>
        /// 构造 FUXA MQTT 集成适配器。
        /// </summary>
        /// <param name="fuxaConnector">FUXA 连接器。</param>
        /// <param name="mqttBridge">MQTT 桥接器。</param>
        /// <param name="configService">配置服务。</param>
        /// <param name="eventBus">网关事件总线。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public FuxaMqttIntegration(
            IFuxaConnector fuxaConnector,
            IMqttBridge mqttBridge,
            ConfigService configService,
            GatewayEventBus eventBus,
            ILogger<FuxaMqttIntegration>? logger = null)
        {
            _fuxaConnector = fuxaConnector ?? throw new ArgumentNullException(nameof(fuxaConnector));
            _mqttBridge = mqttBridge ?? throw new ArgumentNullException(nameof(mqttBridge));
            _configService = configService ?? throw new ArgumentNullException(nameof(configService));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _logger = logger;
        }

        /// <summary>
        /// 启动 FUXA MQTT 集成 — 根据 FuxaConfig.UseMqtt 决定工作模式。
        /// </summary>
        /// <returns>启动任务。</returns>
        public async Task StartAsync()
        {
            if (_isRunning)
            {
                _logger?.LogWarning("FuxaMqttIntegration 已在运行中");
                return;
            }

            var config = _configService.GetFuxaConfig();
            _mqttMode = config.UseMqtt;

            _logger?.LogInformation("启动 FUXA MQTT 集成，模式: {Mode}", _mqttMode ? "MQTT" : "REST-only");

            if (_mqttMode)
            {
                // MQTT 模式：订阅 FUXA 连接器的 Tag 更新事件
                // 当 FuxaTagSyncService 检测到设备状态变化时，通过 MQTT 桥接器推送
                _fuxaConnector.OnTagUpdated += OnTagUpdated;

                _logger?.LogInformation("FUXA MQTT 集成已启动，Tag 更新将通过 MQTT 桥接推送");
            }
            else
            {
                // REST 模式：不订阅事件，Tag 同步通过 FuxaTagSyncService REST API 完成
                _logger?.LogInformation("FUXA 集成为 REST-only 模式，MQTT 集成未激活");
            }

            _isRunning = true;
            await Task.CompletedTask;
        }

        /// <summary>
        /// 停止 FUXA MQTT 集成。
        /// </summary>
        /// <returns>停止任务。</returns>
        public Task StopAsync()
        {
            if (!_isRunning) return Task.CompletedTask;

            _logger?.LogInformation("停止 FUXA MQTT 集成...");

            if (_mqttMode)
            {
                _fuxaConnector.OnTagUpdated -= OnTagUpdated;
            }

            _isRunning = false;
            _logger?.LogInformation("FUXA MQTT 集成已停止");
            return Task.CompletedTask;
        }

        // ═══════════════════════════════════════════════════════════════
        // 事件处理
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// FUXA Tag 值更新事件处理 — 将值变化通过 MQTT 桥接器推送。
        /// 在 MQTT 模式下，FUXA Server 订阅对应的 MQTT 主题即可获取实时值。
        /// </summary>
        private void OnTagUpdated(object? sender, FuxaTagUpdatedEventArgs e)
        {
            try
            {
                // IMqttBridge 已在上行通道中处理 KNX → MQTT 状态推送
                // 此处仅记录日志，实际推送由 MqttBridge.OnGroupMessageReceived 完成
                _logger?.LogDebug("FUXA Tag MQTT 集成通知: Tag={Tag}, Address={Addr}, Value={Value}",
                    e.TagName, e.Address, e.Value);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "FUXA MQTT 集成事件处理异常");
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            StopAsync().Wait(TimeSpan.FromSeconds(5));
            _logger?.LogInformation("FuxaMqttIntegration 已释放");
        }
    }
}
