using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Dpt;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// 轮询引擎实现 — 全点位状态轮询 + 增量同步。
    /// 使用 PeriodicTimer 定期向所有设备点位的状态地址发送 Read 请求，
    /// 同时订阅 IGatewayManager.OnGroupMessageReceived 实现实时增量状态更新。
    /// 内部使用 SemaphoreSlim 控制并发读取数量，防止总线拥塞。
    /// </summary>
    public class PollingEngine : IPollingEngine
    {
        private readonly IGatewayManager _gatewayManager;
        private readonly IDptProcessor _dptProcessor;
        private readonly ILogger<PollingEngine>? _logger;
        private readonly PollingConfig _config;

        private PeriodicTimer? _timer;
        private CancellationTokenSource? _cts;
        private SemaphoreSlim? _semaphore;
        private Func<IEnumerable<DevicePoint>>? _devicePointsProvider;
        private Action<DevicePoint, string>? _pointUpdatedHandler;
        private volatile bool _running;
        private volatile bool _disposed;

        // 状态地址 → 设备点位 的快速查找索引（增量同步用）
        private readonly Dictionary<string, List<DevicePoint>> _statusAddressIndex = new();
        private readonly object _indexLock = new();

        /// <summary>
        /// 构造轮询引擎。
        /// </summary>
        /// <param name="gatewayManager">网关管理器</param>
        /// <param name="dptProcessor">DPT 处理器</param>
        /// <param name="config">轮询配置（如为 null 使用默认配置）</param>
        /// <param name="logger">日志记录器</param>
        public PollingEngine(
            IGatewayManager gatewayManager,
            IDptProcessor dptProcessor,
            PollingConfig? config = null,
            ILogger<PollingEngine>? logger = null)
        {
            _gatewayManager = gatewayManager ?? throw new ArgumentNullException(nameof(gatewayManager));
            _dptProcessor = dptProcessor ?? throw new ArgumentNullException(nameof(dptProcessor));
            _config = config ?? PollingConfig.Default();
            _logger = logger;
        }

        /// <inheritdoc/>
        public bool IsRunning => _running;

        /// <inheritdoc/>
        public PollingConfig Config => _config;

        /// <inheritdoc/>
        public event EventHandler<PollingProgressEventArgs>? OnPollingProgress;

        /// <inheritdoc/>
        public event EventHandler<PointUpdatedEventArgs>? OnPointUpdated;

        /// <inheritdoc/>
        public void SetDevicePointsProvider(Func<IEnumerable<DevicePoint>> provider)
        {
            _devicePointsProvider = provider ?? throw new ArgumentNullException(nameof(provider));
            RebuildStatusAddressIndex();
        }

        /// <inheritdoc/>
        public void SetPointUpdatedHandler(Action<DevicePoint, string> handler)
        {
            _pointUpdatedHandler = handler;
        }

        /// <inheritdoc/>
        public async Task StartAsync()
        {
            if (_running) return;
            if (_devicePointsProvider == null)
            {
                throw new InvalidOperationException("未设置设备点位提供者，请先调用 SetDevicePointsProvider()");
            }

            _running = true;
            _cts = new CancellationTokenSource();
            _semaphore = new SemaphoreSlim(_config.MaxConcurrency, _config.MaxConcurrency);

            // 订阅实时报文（增量同步）
            if (_config.EnableIncrementalSync)
            {
                _gatewayManager.OnGroupMessageReceived += OnGroupMessageReceived;
                _logger?.LogInformation("增量同步已启用 — 订阅实时报文");
            }

            // 启动定时轮询
            _timer = new PeriodicTimer(TimeSpan.FromSeconds(_config.PollingIntervalSec));
            _ = Task.Run(() => TimerLoopAsync(_cts.Token));

            // 启动时立即轮询一次
            if (_config.PollOnStart)
            {
                _ = Task.Run(() => PollOnceAsync());
            }

            _logger?.LogInformation("轮询引擎已启动，间隔 {Interval}秒，并发 {Max}",
                _config.PollingIntervalSec, _config.MaxConcurrency);
        }

        /// <inheritdoc/>
        public async Task StopAsync()
        {
            if (!_running) return;
            _running = false;

            _cts?.Cancel();
            _timer?.Dispose();
            _timer = null;

            if (_config.EnableIncrementalSync)
            {
                _gatewayManager.OnGroupMessageReceived -= OnGroupMessageReceived;
            }

            _logger?.LogInformation("轮询引擎已停止");
        }

        /// <inheritdoc/>
        public async Task<PollingResult> PollOnceAsync()
        {
            if (_devicePointsProvider == null)
            {
                return new PollingResult { Total = 0, Success = 0, Failed = 0 };
            }

            var startTime = DateTime.UtcNow;
            var points = _devicePointsProvider()
                .Where(p => p.Enabled && !string.IsNullOrEmpty(p.StatusAddress))
                .ToList();

            int total = points.Count;
            int completed = 0;
            int failed = 0;

            // 重建索引（确保增量同步查找表最新）
            RebuildStatusAddressIndex();

            // 报告开始
            OnPollingProgress?.Invoke(this, new PollingProgressEventArgs(total, 0, 0, false));

            var tasks = new List<Task>();

            foreach (var point in points)
            {
                // 等待信号量（控制并发）
                if (_cts?.IsCancellationRequested ?? false) break;
                await _semaphore!.WaitAsync();

                tasks.Add(Task.Run(async () =>
                {
                    bool success = false;
                    try
                    {
                        for (int retry = 0; retry <= _config.RetryCount; retry++)
                        {
                            success = await _gatewayManager.RequestGroupValueAsync(point.StatusAddress!);
                            if (success) break;
                            await Task.Delay(100);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogWarning(ex, "轮询点位 {Name}({Address}) 异常",
                            point.Name, point.StatusAddress);
                    }
                    finally
                    {
                        _semaphore!.Release();

                        if (success)
                            Interlocked.Increment(ref completed);
                        else
                            Interlocked.Increment(ref failed);

                        // 报告进度（每 10 个或全部完成时）
                        int done = completed + failed;
                        if (done % 10 == 0 || done == total)
                        {
                            OnPollingProgress?.Invoke(this,
                                new PollingProgressEventArgs(total, completed, failed, done >= total));
                        }
                    }
                }));
            }

            await Task.WhenAll(tasks);

            var result = new PollingResult
            {
                Total = total,
                Success = completed,
                Failed = failed,
                Duration = DateTime.UtcNow - startTime
            };

            OnPollingProgress?.Invoke(this,
                new PollingProgressEventArgs(total, completed, failed, true));

            _logger?.LogInformation("全量轮询完成: {Success}/{Total} 成功，耗时 {Duration}ms",
                result.Success, result.Total, result.Duration.TotalMilliseconds);

            return result;
        }

        // ===================== 内部方法 =====================

        /// <summary>
        /// 定时轮询循环。
        /// </summary>
        private async Task TimerLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _timer != null)
            {
                try
                {
                    await _timer.WaitForNextTickAsync(ct);
                    if (!ct.IsCancellationRequested)
                    {
                        await PollOnceAsync();
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "定时轮询异常");
                }
            }
        }

        /// <summary>
        /// 实时报文接收回调 — 增量同步。
        /// 根据目标组地址查找匹配的设备点位，解码值并更新 CurrentValue。
        /// </summary>
        private void OnGroupMessageReceived(object? sender, GroupMessageEventArgs e)
        {
            if (e.Data == null || e.Data.Length == 0) return;

            List<DevicePoint>? matchedPoints;
            lock (_indexLock)
            {
                if (!_statusAddressIndex.TryGetValue(e.DestinationAddress, out matchedPoints))
                    return;
            }

            foreach (var point in matchedPoints)
            {
                try
                {
                    // 解码报文值
                    string decoded = _dptProcessor.Decode(e.Data, point.DptType);
                    string rawHex = BitConverter.ToString(e.Data).Replace("-", " ");

                    // 更新点位当前值（触发 INotifyPropertyChanged）
                    point.CurrentValue = decoded;

                    // 调用回调
                    _pointUpdatedHandler?.Invoke(point, decoded);

                    // 触发事件
                    OnPointUpdated?.Invoke(this, new PointUpdatedEventArgs(
                        point.Id, point.Name, e.DestinationAddress,
                        decoded, rawHex, point.DptType));
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "增量同步更新点位 {Name} 异常", point.Name);
                }
            }
        }

        /// <summary>
        /// 重建状态地址 → 设备点位 索引。
        /// 每次全量轮询前调用，确保索引与最新点位列表一致。
        /// </summary>
        private void RebuildStatusAddressIndex()
        {
            if (_devicePointsProvider == null) return;

            lock (_indexLock)
            {
                _statusAddressIndex.Clear();

                foreach (var point in _devicePointsProvider())
                {
                    if (!point.Enabled || string.IsNullOrEmpty(point.StatusAddress))
                        continue;

                    if (!_statusAddressIndex.TryGetValue(point.StatusAddress, out var list))
                    {
                        list = new List<DevicePoint>();
                        _statusAddressIndex[point.StatusAddress] = list;
                    }
                    list.Add(point);
                }

                _logger?.LogDebug("状态地址索引已重建: {Count} 个地址", _statusAddressIndex.Count);
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _ = StopAsync();
            _semaphore?.Dispose();
            _cts?.Dispose();
        }
    }
}
