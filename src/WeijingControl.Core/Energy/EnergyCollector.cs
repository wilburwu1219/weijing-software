using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Dpt;
using WeijingControl.Core.InfluxDb;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models;
using WeijingControl.Core.Models.Enums;
using WeijingControl.Core.Storage;
using WeijingControl.Core.Storage.SQLite.Repositories;

namespace WeijingControl.Core.Energy
{
    /// <summary>
    /// 能耗采集实现 — 通过 KNX 总线采集电表数据并写入 InfluxDB。
    /// 双模式采集：
    /// 1. 实时增量采集：订阅 GatewayEventBus，收到电表点位报文时自动记录。
    /// 2. 定时全量采集：PeriodicTimer 按间隔（默认 60s）主动发送 Read 请求。
    /// 支持 TransformRatio 互感器变比换算。
    /// </summary>
    public class EnergyCollector : IEnergyCollector
    {
        private readonly IGatewayManager _gatewayManager;
        private readonly IInfluxDbWriter _influxWriter;
        private readonly IEnergyMeterRepository _meterRepository;
        private readonly IDevicePointRepository _pointRepository;
        private readonly IDptProcessor _dptProcessor;
        private readonly ILogger<EnergyCollector>? _logger;

        private readonly GatewayEventBus _eventBus;

        /// <summary>组地址 → 电表配置映射（增量采集快速查找）</summary>
        private readonly ConcurrentDictionary<string, EnergyMeterInfo> _meterByAddress = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>电表 ID → 电表配置映射</summary>
        private readonly ConcurrentDictionary<string, EnergyMeter> _meters = new(StringComparer.OrdinalIgnoreCase);

        private PeriodicTimer? _timer;
        private CancellationTokenSource? _cts;
        private Task? _timerTask;
        private volatile bool _isRunning;
        private volatile bool _disposed;

        private const int DefaultPollingIntervalSec = 60;

        /// <inheritdoc/>
        public bool IsRunning => _isRunning;

        /// <inheritdoc/>
        public event EventHandler<EnergyCollectedEventArgs>? OnEnergyCollected;

        /// <summary>
        /// 定时采集间隔（秒，默认 60）。
        /// </summary>
        public int PollingIntervalSec { get; set; } = DefaultPollingIntervalSec;

        /// <summary>
        /// 构造能耗采集器。
        /// </summary>
        /// <param name="gatewayManager">KNX 网关管理器。</param>
        /// <param name="influxWriter">InfluxDB 写入器。</param>
        /// <param name="meterRepository">电表配置仓储。</param>
        /// <param name="pointRepository">设备点位仓储。</param>
        /// <param name="dptProcessor">DPT 处理器。</param>
        /// <param name="configService">配置服务。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public EnergyCollector(
            IGatewayManager gatewayManager,
            IInfluxDbWriter influxWriter,
            IEnergyMeterRepository meterRepository,
            IDevicePointRepository pointRepository,
            IDptProcessor dptProcessor,
            ConfigService configService,
            ILogger<EnergyCollector>? logger = null)
        {
            _gatewayManager = gatewayManager ?? throw new ArgumentNullException(nameof(gatewayManager));
            _influxWriter = influxWriter ?? throw new ArgumentNullException(nameof(influxWriter));
            _meterRepository = meterRepository ?? throw new ArgumentNullException(nameof(meterRepository));
            _pointRepository = pointRepository ?? throw new ArgumentNullException(nameof(pointRepository));
            _dptProcessor = dptProcessor ?? throw new ArgumentNullException(nameof(dptProcessor));
            _logger = logger;

            _eventBus = (gatewayManager as GatewayManager)?.EventBus
                ?? new GatewayEventBus(null);
        }

        /// <inheritdoc/>
        public async Task StartAsync()
        {
            if (_isRunning)
            {
                _logger?.LogWarning("EnergyCollector 已在运行中");
                return;
            }

            _logger?.LogInformation("启动能耗采集器...");

            // 加载电表配置
            await LoadMeterConfigsAsync();

            // 订阅 KNX 事件（增量采集）
            _eventBus.GroupMessageReceived += OnGroupMessageReceived;

            // 启动定时全量采集
            _cts = new CancellationTokenSource();
            _timer = new PeriodicTimer(TimeSpan.FromSeconds(PollingIntervalSec));
            _timerTask = Task.Run(() => PollingLoopAsync(_cts.Token));

            _isRunning = true;
            _logger?.LogInformation("能耗采集器已启动，已加载 {Count} 个电表，采集间隔 {Interval}s",
                _meters.Count, PollingIntervalSec);
        }

        /// <inheritdoc/>
        public async Task StopAsync()
        {
            if (!_isRunning) return;

            _logger?.LogInformation("停止能耗采集器...");

            // 取消定时器
            _cts?.Cancel();
            _timer?.Dispose();
            _timer = null;

            if (_timerTask != null)
            {
                try
                {
                    await _timerTask;
                }
                catch (OperationCanceledException) { /* 正常取消 */ }
            }

            // 取消事件订阅
            _eventBus.GroupMessageReceived -= OnGroupMessageReceived;

            _isRunning = false;
            _logger?.LogInformation("能耗采集器已停止");
        }

        /// <inheritdoc/>
        public async Task<double?> CollectReadingAsync(EnergyMeter meter)
        {
            if (meter == null || string.IsNullOrEmpty(meter.PointId))
            {
                return null;
            }

            // 查找设备点位的组地址
            if (!_meterByAddress.Values.Any(m => m.Meter.Id == meter.Id))
            {
                _logger?.LogWarning("电表 {MeterId} 未在映射中找到", meter.Id);
                return null;
            }

            var meterInfo = _meterByAddress.Values.First(m => m.Meter.Id == meter.Id);
            var ga = meterInfo.StatusAddress;

            if (string.IsNullOrEmpty(ga))
            {
                _logger?.LogWarning("电表 {MeterId} 无状态地址", meter.Id);
                return null;
            }

            // 发送 Read 请求
            var success = await _gatewayManager.RequestGroupValueAsync(ga);
            if (!success)
            {
                _logger?.LogWarning("电表 {MeterId} Read 请求失败: GA={Ga}", meter.Id, ga);
                return null;
            }

            // 等待响应（短暂等待总线回复）
            await Task.Delay(500);

            // 检查是否有最新读数
            if (meterInfo.LastValue.HasValue)
            {
                return meterInfo.LastValue.Value;
            }

            return null;
        }

        /// <summary>
        /// 加载电表配置并构建映射。
        /// </summary>
        private async Task LoadMeterConfigsAsync()
        {
            _meters.Clear();
            _meterByAddress.Clear();

            // 加载所有启用的电表
            var meterEntities = await _meterRepository.GetEnabledMetersAsync();

            // 加载所有启用的设备点位（用于查找 StatusAddress）
            var pointEntities = await _pointRepository.GetEnabledPointsAsync();
            var pointById = pointEntities.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);

            foreach (var meterEntity in meterEntities)
            {
                var meter = new EnergyMeter
                {
                    Id = meterEntity.Id,
                    PointId = meterEntity.PointId,
                    MeterId = meterEntity.MeterId,
                    Location = meterEntity.Location,
                    DeviceType = meterEntity.DeviceType,
                    TransformRatio = meterEntity.TransformRatio,
                    Enabled = meterEntity.Enabled
                };

                _meters[meter.Id] = meter;

                // 查找关联的设备点位以获取 StatusAddress 和 DptType
                if (pointById.TryGetValue(meter.PointId, out var pointEntity))
                {
                    var statusAddress = !string.IsNullOrEmpty(pointEntity.StatusAddress)
                        ? pointEntity.StatusAddress
                        : pointEntity.ControlAddress;

                    if (!string.IsNullOrEmpty(statusAddress))
                    {
                        _meterByAddress[statusAddress] = new EnergyMeterInfo
                        {
                            Meter = meter,
                            StatusAddress = statusAddress,
                            DptType = pointEntity.DptType,
                            Location = meter.Location,
                            DeviceType = meter.DeviceType
                        };

                        _logger?.LogDebug("注册电表: MeterId={MeterId}, PointId={PointId}, GA={Ga}, Ratio={Ratio}",
                            meter.MeterId, meter.PointId, statusAddress, meter.TransformRatio);
                    }
                }
            }
        }

        /// <summary>
        /// 定时全量采集循环。
        /// </summary>
        /// <param name="cancellationToken">取消令牌。</param>
        private async Task PollingLoopAsync(CancellationToken cancellationToken)
        {
            _logger?.LogInformation("能耗定时采集循环已启动，间隔 {Interval}s", PollingIntervalSec);

            // 首次立即执行
            await PollAllMetersAsync();

            while (_timer != null && !cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await _timer.WaitForNextTickAsync(cancellationToken);
                    await PollAllMetersAsync();
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "能耗定时采集异常");
                }
            }
        }

        /// <summary>
        /// 遍历所有电表发送 Read 请求。
        /// </summary>
        private async Task PollAllMetersAsync()
        {
            if (_meterByAddress.IsEmpty) return;

            _logger?.LogDebug("开始全量采集 {Count} 个电表", _meterByAddress.Count);

            foreach (var kvp in _meterByAddress)
            {
                try
                {
                    await _gatewayManager.RequestGroupValueAsync(kvp.Key);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "电表 Read 请求失败: GA={Ga}", kvp.Key);
                }
            }
        }

        /// <summary>
        /// KNX 报文接收事件处理（增量采集）。
        /// 收到电表点位报文 → DPT 解码 → 变比换算 → 写入 InfluxDB。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">报文事件参数。</param>
        private async void OnGroupMessageReceived(object? sender, GroupMessageEventArgs e)
        {
            try
            {
                // 检查是否为电表点位
                if (!_meterByAddress.TryGetValue(e.DestinationAddress, out var meterInfo))
                {
                    return; // 非电表点位，跳过
                }

                if (e.Data == null || e.Data.Length == 0) return;

                // DPT 解码
                string decodedValue;
                try
                {
                    decodedValue = _dptProcessor.Decode(e.Data, meterInfo.DptType);
                }
                catch (Exception ex)
                {
                    _logger?.LogDebug(ex, "电表 DPT 解码失败: DPT={Dpt}, GA={Ga}",
                        meterInfo.DptType, e.DestinationAddress);
                    return;
                }

                // 解析数值
                if (!double.TryParse(ExtractNumericValue(decodedValue), out double rawValue))
                {
                    _logger?.LogWarning("无法解析电表数值: Decoded={Value}, GA={Ga}",
                        decodedValue, e.DestinationAddress);
                    return;
                }

                // 变比换算
                double adjustedValue = rawValue * meterInfo.Meter.TransformRatio;

                // 更新最新读数
                meterInfo.LastValue = adjustedValue;

                // 写入 InfluxDB
                var record = new EnergyRecord
                {
                    Timestamp = e.Timestamp,
                    MeterId = meterInfo.Meter.MeterId,
                    PointId = meterInfo.Meter.PointId,
                    Location = meterInfo.Location,
                    DeviceType = meterInfo.DeviceType,
                    Value = adjustedValue,
                    Unit = "kWh",
                    DataSource = EnergyDataSource.KnxBus
                };

                await _influxWriter.WriteEnergy(record);

                // 触发事件
                OnEnergyCollected?.Invoke(this, new EnergyCollectedEventArgs(
                    meterInfo.Meter.MeterId,
                    meterInfo.Meter.PointId,
                    adjustedValue,
                    "kWh"));

                _logger?.LogDebug("能耗采集: Meter={MeterId}, Raw={Raw}, Adjusted={Adjusted}, GA={Ga}",
                    meterInfo.Meter.MeterId, rawValue, adjustedValue, e.DestinationAddress);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "能耗采集异常: GA={Address}", e.DestinationAddress);
            }
        }

        /// <summary>
        /// 从解码值中提取数值部分。
        /// 如 "21.5 °C" → "21.5", "On (1)" → "1", "50%" → "50"
        /// </summary>
        /// <param name="decodedValue">解码后的字符串值。</param>
        /// <returns>数值字符串。</returns>
        private static string ExtractNumericValue(string decodedValue)
        {
            if (string.IsNullOrWhiteSpace(decodedValue))
            {
                return "0";
            }

            // 尝试提取括号中的数字
            var match = System.Text.RegularExpressions.Regex.Match(decodedValue, @"[-+]?\d+\.?\d*");
            return match.Success ? match.Value : "0";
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

            _cts?.Dispose();
            _timer?.Dispose();
            _logger?.LogInformation("EnergyCollector 已释放");
        }

        /// <summary>
        /// 电表信息内部类 — 缓存电表配置和运行时状态。
        /// </summary>
        private class EnergyMeterInfo
        {
            /// <summary>电表配置</summary>
            public EnergyMeter Meter { get; set; } = new();

            /// <summary>状态组地址</summary>
            public string StatusAddress { get; set; } = string.Empty;

            /// <summary>DPT 类型</summary>
            public string DptType { get; set; } = string.Empty;

            /// <summary>安装位置</summary>
            public string Location { get; set; } = string.Empty;

            /// <summary>设备类型</summary>
            public string DeviceType { get; set; } = string.Empty;

            /// <summary>最新读数（可空）</summary>
            public double? LastValue { get; set; }
        }
    }
}
