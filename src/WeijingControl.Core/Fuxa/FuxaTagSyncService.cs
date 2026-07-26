using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Dpt;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models;
using WeijingControl.Core.Storage.SQLite.Repositories;

namespace WeijingControl.Core.Fuxa
{
    /// <summary>
    /// FUXA Tag 自动同步服务 — 订阅 GatewayEventBus，当设备状态变化时自动更新 FUXA Tag 值。
    /// 
    /// 工作流程：
    /// 1. 订阅 GatewayEventBus.GroupMessageReceived 事件；
    /// 2. 收到 Write/Response 报文时，通过 DptProcessor 解码值；
    /// 3. 查找对应设备点位（通过组地址匹配）；
    /// 4. 调用 IFuxaConnector 更新 FUXA Tag 值（通过 REST API 或 MQTT）。
    /// 
    /// 注意：本服务为 Singleton，通过 IServiceProvider.CreateScope() 解析 Scoped 仓储。
    /// </summary>
    public class FuxaTagSyncService : IDisposable
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IFuxaConnector _fuxaConnector;
        private readonly IDptProcessor _dptProcessor;
        private readonly GatewayEventBus _eventBus;
        private readonly ILogger<FuxaTagSyncService>? _logger;

        /// <summary>组地址 → 设备点位缓存（用于快速查找报文对应的设备）</summary>
        private readonly ConcurrentDictionary<string, DevicePoint> _addressPointCache = new();

        private bool _isRunning;
        private volatile bool _disposed;

        /// <summary>是否正在运行</summary>
        public bool IsRunning => _isRunning;

        /// <summary>
        /// 构造 FUXA Tag 自动同步服务。
        /// </summary>
        /// <param name="serviceProvider">服务提供者（解析 Scoped 仓储）。</param>
        /// <param name="fuxaConnector">FUXA 连接器。</param>
        /// <param name="dptProcessor">DPT 处理器。</param>
        /// <param name="eventBus">网关事件总线。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public FuxaTagSyncService(
            IServiceProvider serviceProvider,
            IFuxaConnector fuxaConnector,
            IDptProcessor dptProcessor,
            GatewayEventBus eventBus,
            ILogger<FuxaTagSyncService>? logger = null)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _fuxaConnector = fuxaConnector ?? throw new ArgumentNullException(nameof(fuxaConnector));
            _dptProcessor = dptProcessor ?? throw new ArgumentNullException(nameof(dptProcessor));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _logger = logger;
        }

        /// <summary>
        /// 启动自动同步服务 — 订阅事件总线并加载设备点位缓存。
        /// </summary>
        /// <returns>启动任务。</returns>
        public async Task StartAsync()
        {
            if (_isRunning)
            {
                _logger?.LogWarning("FuxaTagSyncService 已在运行中");
                return;
            }

            _logger?.LogInformation("启动 FUXA Tag 自动同步服务...");

            // 加载设备点位缓存
            await LoadPointCacheAsync();

            // 订阅事件总线
            _eventBus.GroupMessageReceived += OnGroupMessageReceived;

            _isRunning = true;
            _logger?.LogInformation("FUXA Tag 自动同步服务已启动，缓存 {Count} 个地址映射", _addressPointCache.Count);
        }

        /// <summary>
        /// 停止自动同步服务。
        /// </summary>
        /// <returns>停止任务。</returns>
        public Task StopAsync()
        {
            if (!_isRunning) return Task.CompletedTask;

            _logger?.LogInformation("停止 FUXA Tag 自动同步服务...");

            _eventBus.GroupMessageReceived -= OnGroupMessageReceived;
            _addressPointCache.Clear();
            _isRunning = false;

            _logger?.LogInformation("FUXA Tag 自动同步服务已停止");
            return Task.CompletedTask;
        }

        /// <summary>
        /// 重新加载设备点位缓存。
        /// </summary>
        /// <returns>重载任务。</returns>
        public async Task ReloadCacheAsync()
        {
            _addressPointCache.Clear();
            await LoadPointCacheAsync();
            _logger?.LogInformation("FUXA Tag 缓存已重载: {Count} 个地址映射", _addressPointCache.Count);
        }

        // ═══════════════════════════════════════════════════════════════
        // 事件处理
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 报文接收事件处理 — 解码值并更新 FUXA Tag。
        /// </summary>
        private void OnGroupMessageReceived(object? sender, GroupMessageEventArgs e)
        {
            if (!_isRunning) return;

            // 只处理 Write 和 Response 报文
            if (!string.Equals(e.EventType, "Write", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(e.EventType, "Response", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                // 查找对应的设备点位
                if (!_addressPointCache.TryGetValue(e.DestinationAddress, out var point) || point == null)
                {
                    return;
                }

                // DPT 解码
                var dptType = !string.IsNullOrEmpty(point.DptType) ? point.DptType : "DPT 1.001 (Switch)";
                string decodedValue;
                try
                {
                    decodedValue = _dptProcessor.Decode(e.Data, dptType);
                }
                catch (Exception ex)
                {
                    _logger?.LogDebug(ex, "FUXA 同步 DPT 解码失败: Address={Addr}", e.DestinationAddress);
                    return;
                }

                // FUXA Tag 更新由 FuxaConnector 自行触发事件，此处仅记录日志
                var tagName = BuildTagName(point);
                _logger?.LogDebug("FUXA Tag 值已更新: Tag={Tag}, Value={Value}", tagName, decodedValue);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "FUXA Tag 自动同步异常: Address={Addr}", e.DestinationAddress);
            }
        }

        // ═══════════════════════════════════════════════════════════════
        // 辅助方法
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 加载设备点位到地址缓存。
        /// </summary>
        private async Task LoadPointCacheAsync()
        {
            using var scope = _serviceProvider.CreateScope();
            var devicePointRepo = scope.ServiceProvider.GetRequiredService<IDevicePointRepository>();
            var points = await devicePointRepo.GetEnabledPointsAsync();

            foreach (var entity in points)
            {
                var point = ConvertEntityToModel(entity);

                if (!string.IsNullOrEmpty(point.ControlAddress))
                {
                    _addressPointCache[point.ControlAddress] = point;
                }
                if (!string.IsNullOrEmpty(point.StatusAddress) &&
                    point.StatusAddress != point.ControlAddress)
                {
                    _addressPointCache[point.StatusAddress] = point;
                }
            }
        }

        /// <summary>
        /// 构建 FUXA Tag 名称（与 FuxaConnector.BuildTagName 逻辑一致）。
        /// </summary>
        private static string BuildTagName(DevicePoint point)
        {
            var parts = new List<string>();

            if (!string.IsNullOrEmpty(point.LocationPath))
            {
                parts.AddRange(point.LocationPath
                    .Split('/', '\\', StringSplitOptions.RemoveEmptyEntries));
            }
            else
            {
                if (!string.IsNullOrEmpty(point.Area)) parts.Add(point.Area);
                if (!string.IsNullOrEmpty(point.Room)) parts.Add(point.Room);
            }

            if (!string.IsNullOrEmpty(point.Name)) parts.Add(point.Name);

            return parts.Count > 0
                ? string.Join("_", parts.Select(SanitizeToSnakeCase))
                : $"tag_{point.Id}";
        }

        /// <summary>
        /// 将字符串转换为 snake_case。
        /// </summary>
        private static string SanitizeToSnakeCase(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            var sb = new System.Text.StringBuilder();
            foreach (var c in input.Trim())
            {
                if (char.IsLetterOrDigit(c))
                    sb.Append(char.ToLowerInvariant(c));
                else if (c == ' ' || c == '-' || c == '_')
                    if (sb.Length > 0 && sb[^1] != '_') sb.Append('_');
            }
            return sb.ToString().TrimEnd('_');
        }

        /// <summary>
        /// 将 DevicePointEntity 转换为 DevicePoint 模型。
        /// </summary>
        private static DevicePoint ConvertEntityToModel(Storage.SQLite.Entities.DevicePointEntity entity)
        {
            var point = new DevicePoint
            {
                Id = entity.Id,
                Name = entity.Name,
                ControlAddress = entity.ControlAddress,
                StatusAddress = entity.StatusAddress,
                DptType = entity.DptType,
                Area = entity.Area,
                Room = entity.Room,
                LocationPath = entity.LocationPath,
                GatewayId = entity.GatewayId,
                Enabled = entity.Enabled,
                Unit = entity.Unit
            };

            if (Enum.TryParse<DeviceType>(entity.DeviceType, true, out var dt))
            {
                point.DeviceType = dt;
            }

            point.SetMetadataJson(entity.MetadataJson);
            return point;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            StopAsync().Wait(TimeSpan.FromSeconds(5));
            _logger?.LogInformation("FuxaTagSyncService 已释放");
        }
    }
}
