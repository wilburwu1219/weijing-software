using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Models;
using WeijingControl.Core.Models.Enums;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// 多网关管理器实现 — 统一管理 ≤254 个 KNX IP 网关。
    /// 维护 ConcurrentDictionary 网关池，支持负载均衡选择、健康监控、
    /// 断线重连和事件转发。所有公开方法线程安全。
    /// </summary>
    public class GatewayManager : IGatewayManager
    {
        private readonly ConcurrentDictionary<string, IKnxGateway> _gateways = new();
        private readonly Dictionary<LoadBalanceStrategy, IGatewaySelector> _selectors = new();
        private readonly GatewayHealthMonitor _healthMonitor;
        private readonly GatewayEventBus _eventBus;
        private readonly ILogger<GatewayManager>? _logger;
        private LoadBalanceStrategy _currentStrategy = LoadBalanceStrategy.RoundRobin;
        private volatile bool _disposed;

        /// <summary>
        /// 构造网关管理器。
        /// </summary>
        /// <param name="logger">日志记录器</param>
        /// <param name="healthMonitor">健康监控器（如为 null 则自动创建默认实例）</param>
        public GatewayManager(
            ILogger<GatewayManager>? logger = null,
            GatewayHealthMonitor? healthMonitor = null)
        {
            _logger = logger;

            // 初始化选择策略
            _selectors[LoadBalanceStrategy.RoundRobin] = new RoundRobinSelector();
            _selectors[LoadBalanceStrategy.LeastLoad] = new LeastLoadSelector();
            _selectors[LoadBalanceStrategy.Nearest] = new NearestGatewaySelector();

            // 初始化事件总线
            _eventBus = new GatewayEventBus(logger is not null
                ? Microsoft.Extensions.Logging.LoggerFactoryExtensions.CreateLogger<GatewayEventBus>(
                    new Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory())
                : null);

            // 初始化健康监控器
            _healthMonitor = healthMonitor ?? new GatewayHealthMonitor(logger: null);
            _healthMonitor.ResolveGateway = id => GetGateway(id);
        }

        /// <inheritdoc/>
        public int ConnectedCount => _gateways.Values.Count(g => g.Status == GatewayStatus.Connected);

        /// <inheritdoc/>
        public int TotalCount => _gateways.Count;

        /// <inheritdoc/>
        public event EventHandler<GatewayStateEventArgs>? OnGatewayStateChanged;

        /// <inheritdoc/>
        public event EventHandler<GroupMessageEventArgs>? OnGroupMessageReceived;

        /// <summary>
        /// 设置当前负载均衡策略。
        /// </summary>
        /// <param name="strategy">策略枚举</param>
        public void SetLoadBalanceStrategy(LoadBalanceStrategy strategy)
        {
            _currentStrategy = strategy;
            _logger?.LogInformation("负载均衡策略切换为: {Strategy}", strategy);
        }

        /// <summary>
        /// 获取事件总线实例（供 TelegramLogger、MqttBridge 等订阅）。
        /// </summary>
        public GatewayEventBus EventBus => _eventBus;

        /// <summary>
        /// 获取健康监控器实例。
        /// </summary>
        public GatewayHealthMonitor HealthMonitor => _healthMonitor;

        /// <inheritdoc/>
        public void RegisterGateway(GatewayConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (string.IsNullOrEmpty(config.Id)) throw new ArgumentException("网关 ID 不能为空", nameof(config));

            var gateway = new KnxIpGateway(config, _logger is not null
                ? Microsoft.Extensions.Logging.LoggerFactoryExtensions.CreateLogger<KnxIpGateway>(
                    new Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory())
                : null);

            // 订阅网关事件
            gateway.OnMessageReceived += OnGatewayMessageReceived;
            gateway.OnStateChanged += OnGatewayStateChangedInternal;

            if (_gateways.TryAdd(config.Id, gateway))
            {
                _healthMonitor.RegisterGateway(gateway);
                _logger?.LogInformation("网关 {Name}({Id}) 已注册 ({Mode})",
                    config.Name, config.Id, config.ConnectionMode);
            }
            else
            {
                _logger?.LogWarning("网关 {Id} 已存在，注册失败", config.Id);
                gateway.Dispose();
            }
        }

        /// <inheritdoc/>
        public void UnregisterGateway(string gatewayId)
        {
            if (_gateways.TryRemove(gatewayId, out var gateway))
            {
                gateway.OnMessageReceived -= OnGatewayMessageReceived;
                gateway.OnStateChanged -= OnGatewayStateChangedInternal;

                _healthMonitor.UnregisterGateway(gatewayId);

                _ = gateway.DisconnectAsync();
                gateway.Dispose();

                _logger?.LogInformation("网关 {Id} 已注销", gatewayId);
            }
        }

        /// <inheritdoc/>
        public async Task ConnectAllAsync()
        {
            _logger?.LogInformation("开始连接所有网关，共 {Count} 个", _gateways.Count);

            var enabledGateways = _gateways.Values
                .Where(g => g.Config.Enabled)
                .ToList();

            // 分批连接（每批 20 个，避免瞬时连接风暴）
            const int batchSize = 20;
            for (int i = 0; i < enabledGateways.Count; i += batchSize)
            {
                var batch = enabledGateways.Skip(i).Take(batchSize);
                var tasks = batch.Select(g => g.ConnectAsync());
                await Task.WhenAll(tasks);

                if (i + batchSize < enabledGateways.Count)
                {
                    await Task.Delay(500); // 批次间 500ms 间隔
                }
            }

            // 启动健康监控
            _healthMonitor.Start();

            _logger?.LogInformation("网关连接完成，已连接 {Connected}/{Total}",
                ConnectedCount, TotalCount);
        }

        /// <inheritdoc/>
        public async Task DisconnectAllAsync()
        {
            _healthMonitor.Stop();

            var tasks = _gateways.Values.Select(g => g.DisconnectAsync());
            await Task.WhenAll(tasks);

            _logger?.LogInformation("所有网关已断开");
        }

        /// <inheritdoc/>
        public IKnxGateway? GetGateway(string gatewayId)
        {
            _gateways.TryGetValue(gatewayId, out var gateway);
            return gateway;
        }

        /// <inheritdoc/>
        public IReadOnlyList<IKnxGateway> GetAllGateways()
        {
            return _gateways.Values.ToList().AsReadOnly();
        }

        /// <inheritdoc/>
        public IKnxGateway? SelectGateway(string? deviceLocation = null)
        {
            // 获取所有已连接的网关
            var connectedGateways = _gateways.Values
                .Where(g => g.Status == GatewayStatus.Connected)
                .ToList();

            if (connectedGateways.Count == 0)
            {
                _logger?.LogWarning("无可用网关（已连接数=0）");
                return null;
            }

            // 如果指定了设备位置，尝试找到关联网关
            if (!string.IsNullOrEmpty(deviceLocation))
            {
                // 简化实现：暂不基于位置路由，直接使用负载均衡策略
                // P2 可扩展为基于 location_path → gateway_id 映射选择
            }

            // 使用当前策略选择网关
            var selector = _selectors.TryGetValue(_currentStrategy, out var s)
                ? s
                : _selectors[LoadBalanceStrategy.RoundRobin];

            var selected = selector.Select(connectedGateways);

            // Nearest 策略需要记录成功通信
            if (selected != null && selector is NearestGatewaySelector nearest)
            {
                nearest.RecordSuccess(selected.Id);
            }

            return selected;
        }

        /// <inheritdoc/>
        public async Task<bool> WriteGroupValueAsync(string groupAddress, byte[] data)
        {
            var gateway = SelectGateway();
            if (gateway == null)
            {
                _logger?.LogError("写入失败：无可用网关，地址={Address}", groupAddress);
                return false;
            }

            bool success = await gateway.WriteGroupValueAsync(groupAddress, data);

            // 如果写入失败，尝试其他网关
            if (!success)
            {
                _logger?.LogWarning("网关 {Name} 写入 {Address} 失败，尝试其他网关",
                    gateway.Name, groupAddress);

                var otherGateways = _gateways.Values
                    .Where(g => g.Id != gateway.Id && g.Status == GatewayStatus.Connected)
                    .ToList();

                foreach (var altGateway in otherGateways)
                {
                    success = await altGateway.WriteGroupValueAsync(groupAddress, data);
                    if (success) break;
                }
            }

            return success;
        }

        /// <inheritdoc/>
        public async Task<byte[]?> ReadGroupValueAsync(string groupAddress)
        {
            var gateway = SelectGateway();
            if (gateway == null)
            {
                _logger?.LogError("读取失败：无可用网关，地址={Address}", groupAddress);
                return null;
            }

            var result = await gateway.ReadGroupValueAsync(groupAddress, TimeSpan.FromSeconds(5));

            // 如果读取失败，尝试其他网关
            if (result == null)
            {
                var otherGateways = _gateways.Values
                    .Where(g => g.Id != gateway.Id && g.Status == GatewayStatus.Connected)
                    .ToList();

                foreach (var altGateway in otherGateways)
                {
                    result = await altGateway.ReadGroupValueAsync(groupAddress, TimeSpan.FromSeconds(5));
                    if (result != null) break;
                }
            }

            return result;
        }

        /// <inheritdoc/>
        public async Task<bool> RequestGroupValueAsync(string groupAddress)
        {
            var gateway = SelectGateway();
            if (gateway == null)
            {
                _logger?.LogError("请求失败：无可用网关，地址={Address}", groupAddress);
                return false;
            }

            // 向所有已连接网关发送 Read 请求（Routing 模式下多网关可同时接收）
            var connectedGateways = _gateways.Values
                .Where(g => g.Status == GatewayStatus.Connected)
                .ToList();

            bool anySuccess = false;
            foreach (var gw in connectedGateways)
            {
                if (await gw.RequestGroupValueAsync(groupAddress))
                {
                    anySuccess = true;
                }
            }

            return anySuccess;
        }

        // ===================== 事件转发 =====================

        /// <summary>
        /// 网关报文接收事件转发。
        /// </summary>
        private void OnGatewayMessageReceived(object? sender, GroupMessageEventArgs e)
        {
            // 更新健康监控心跳
            _healthMonitor.UpdateHeartbeat(e.GatewayId);

            // 转发给管理器级订阅者
            try
            {
                OnGroupMessageReceived?.Invoke(this, e);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "管理器级报文事件转发异常");
            }

            // 转发给事件总线
            _eventBus.PublishGroupMessage(e);
        }

        /// <summary>
        /// 网关状态变更事件转发。
        /// </summary>
        private void OnGatewayStateChangedInternal(object? sender, GatewayStateEventArgs e)
        {
            _logger?.LogInformation("网关 {Name}({Id}) 状态变更: {Old} → {New}",
                e.GatewayName, e.GatewayId, e.OldStatus, e.NewStatus);

            // 转发给管理器级订阅者
            try
            {
                OnGatewayStateChanged?.Invoke(this, e);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "管理器级状态事件转发异常");
            }

            // 转发给事件总线
            _eventBus.PublishGatewayStateChanged(e);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _healthMonitor.Dispose();

            foreach (var gateway in _gateways.Values)
            {
                try
                {
                    _ = gateway.DisconnectAsync();
                    gateway.Dispose();
                }
                catch { /* 忽略销毁异常 */ }
            }

            _gateways.Clear();
        }
    }
}
