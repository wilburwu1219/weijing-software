using System;
using System.Threading;
using System.Threading.Tasks;
using Knx.Falcon;
using Knx.Falcon.Configuration;
using Knx.Falcon.Sdk;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Models;
using WeijingControl.Core.Models.Enums;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// KNX IP 网关实现 — 封装 Falcon SDK KnxBus 实例。
    /// 支持 Routing（组播）和 Tunneling（隧道）两种连接模式。
    /// 内部维护 KnxBus 生命周期、事件订阅转发和线程安全的状态管理。
    /// </summary>
    public class KnxIpGateway : IKnxGateway
    {
        private KnxBus? _bus;
        private readonly GatewayConfig _config;
        private readonly ILogger<KnxIpGateway>? _logger;
        private GatewayStatus _status = GatewayStatus.Disconnected;
        private int _activeConnectionCount;
        private DateTime _lastHeartbeat = DateTime.UtcNow;
        private readonly object _statusLock = new();
        private bool _disposed;

        /// <summary>
        /// 构造 KNX IP 网关实例。
        /// </summary>
        /// <param name="config">网关配置</param>
        /// <param name="logger">日志记录器</param>
        public KnxIpGateway(GatewayConfig config, ILogger<KnxIpGateway>? logger = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _logger = logger;
        }

        /// <inheritdoc/>
        public string Id => _config.Id;

        /// <inheritdoc/>
        public string Name => _config.Name;

        /// <inheritdoc/>
        public GatewayConfig Config => _config;

        /// <inheritdoc/>
        public GatewayStatus Status
        {
            get { lock (_statusLock) { return _status; } }
        }

        /// <inheritdoc/>
        public int ActiveConnectionCount => Interlocked.CompareExchange(ref _activeConnectionCount, 0, 0);

        /// <inheritdoc/>
        public DateTime LastHeartbeat => _lastHeartbeat;

        /// <inheritdoc/>
        public event EventHandler<GroupMessageEventArgs>? OnMessageReceived;

        /// <inheritdoc/>
        public event EventHandler<GatewayStateEventArgs>? OnStateChanged;

        /// <inheritdoc/>
        public async Task<bool> ConnectAsync()
        {
            if (_disposed) return false;

            SetStatus(GatewayStatus.Connecting);

            try
            {
                var parameters = CreateConnectorParameters();
                _bus = new KnxBus(parameters);
                RegisterBusEvents();

                await _bus.ConnectAsync();

                UpdateHeartbeat();
                SetStatus(GatewayStatus.Connected);
                _logger?.LogInformation("网关 {Name}({Id}) 连接成功 ({Mode})",
                    Name, Id, _config.ConnectionMode);
                return true;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "网关 {Name}({Id}) 连接失败: {Message}",
                    Name, Id, ex.Message);
                SetStatus(GatewayStatus.Error);
                CleanupBus();
                return false;
            }
        }

        /// <inheritdoc/>
        public async Task DisconnectAsync()
        {
            if (_bus == null) return;

            try
            {
                UnregisterBusEvents();
                await _bus.DisposeAsync();
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "网关 {Name}({Id}) 断开连接异常", Name, Id);
            }
            finally
            {
                CleanupBus();
                SetStatus(GatewayStatus.Disconnected);
            }
        }

        /// <inheritdoc/>
        public async Task<bool> WriteGroupValueAsync(string groupAddress, byte[] data)
        {
            if (_bus == null || Status != GatewayStatus.Connected)
            {
                _logger?.LogWarning("网关 {Name} 未连接，无法写入 {Address}", Name, groupAddress);
                return false;
            }

            Interlocked.Increment(ref _activeConnectionCount);
            try
            {
                var ga = GroupAddress.Parse(groupAddress);
                var gv = new GroupValue(data ?? Array.Empty<byte>());
                var prio = MessagePriority.Low;

                await _bus.WriteGroupValueAsync(ga, gv, prio, CancellationToken.None);
                UpdateHeartbeat();
                return true;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "网关 {Name} 写入 {Address} 失败: {Message}",
                    Name, groupAddress, ex.Message);
                return false;
            }
            finally
            {
                Interlocked.Decrement(ref _activeConnectionCount);
            }
        }

        /// <inheritdoc/>
        public async Task<byte[]?> ReadGroupValueAsync(string groupAddress, TimeSpan timeout)
        {
            if (_bus == null || Status != GatewayStatus.Connected)
            {
                _logger?.LogWarning("网关 {Name} 未连接，无法读取 {Address}", Name, groupAddress);
                return null;
            }

            Interlocked.Increment(ref _activeConnectionCount);
            try
            {
                var ga = GroupAddress.Parse(groupAddress);
                var prio = MessagePriority.Low;

                var result = await _bus.ReadGroupValueAsync(ga, timeout, prio, CancellationToken.None);
                UpdateHeartbeat();
                return result?.Value;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "网关 {Name} 读取 {Address} 失败: {Message}",
                    Name, groupAddress, ex.Message);
                return null;
            }
            finally
            {
                Interlocked.Decrement(ref _activeConnectionCount);
            }
        }

        /// <inheritdoc/>
        public async Task<bool> RequestGroupValueAsync(string groupAddress)
        {
            if (_bus == null || Status != GatewayStatus.Connected)
            {
                return false;
            }

            Interlocked.Increment(ref _activeConnectionCount);
            try
            {
                var ga = GroupAddress.Parse(groupAddress);
                var prio = MessagePriority.Low;

                await _bus.RequestGroupValueAsync(ga, prio, CancellationToken.None);
                return true;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "网关 {Name} 请求读取 {Address} 失败: {Message}",
                    Name, groupAddress, ex.Message);
                return false;
            }
            finally
            {
                Interlocked.Decrement(ref _activeConnectionCount);
            }
        }

        /// <inheritdoc/>
        public async Task<bool> ReconnectAsync()
        {
            _logger?.LogInformation("网关 {Name}({Id}) 开始重连", Name, Id);

            // 先断开旧连接
            await DisconnectAsync();

            // 等待重连间隔
            var delaySec = Math.Max(1, _config.ReconnectIntervalSec);
            await Task.Delay(TimeSpan.FromSeconds(delaySec));

            // 重新连接
            return await ConnectAsync();
        }

        /// <inheritdoc/>
        public void UpdateHeartbeat()
        {
            _lastHeartbeat = DateTime.UtcNow;
        }

        // ===================== 内部方法 =====================

        /// <summary>
        /// 根据 Config 创建 Falcon SDK 连接参数。
        /// </summary>
        private ConnectorParameters CreateConnectorParameters()
        {
            if (_config.ConnectionMode == GatewayConnectionMode.Routing)
            {
                if (!string.IsNullOrEmpty(_config.LocalIp))
                {
                    var ipAddr = System.Net.IPAddress.Parse(_config.LocalIp);
                    return new IpRoutingConnectorParameters(ipAddr);
                }
                return new IpRoutingConnectorParameters();
            }
            else
            {
                return new IpTunnelingConnectorParameters
                {
                    HostAddress = _config.IpAddress,
                    IpPort = _config.Port,
                    UseNat = false
                };
            }
        }

        /// <summary>
        /// 注册 KnxBus 事件订阅。
        /// </summary>
        private void RegisterBusEvents()
        {
            if (_bus == null) return;
            _bus.GroupMessageReceived += OnBusMessageReceived;
            _bus.ConnectionStateChanged += OnBusConnectionStateChanged;
        }

        /// <summary>
        /// 注销 KnxBus 事件订阅。
        /// </summary>
        private void UnregisterBusEvents()
        {
            if (_bus == null) return;
            _bus.GroupMessageReceived -= OnBusMessageReceived;
            _bus.ConnectionStateChanged -= OnBusConnectionStateChanged;
        }

        /// <summary>
        /// Falcon SDK 报文接收回调 — 转换为自定义 GroupMessageEventArgs 并转发。
        /// </summary>
        private void OnBusMessageReceived(object? sender, GroupEventArgs e)
        {
            UpdateHeartbeat();

            try
            {
                var args = new GroupMessageEventArgs(
                    gatewayId: Id,
                    destinationAddress: e.DestinationAddress.ToString(),
                    sourceAddress: e.SourceAddress.ToString(),
                    data: e.Value?.Value ?? Array.Empty<byte>(),
                    eventType: e.EventType.ToString(),
                    priority: e.MessagePriority.ToString()
                );

                OnMessageReceived?.Invoke(this, args);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "网关 {Name} 报文转发异常", Name);
            }
        }

        /// <summary>
        /// Falcon SDK 连接状态变更回调 — 转换为 GatewayStatus 并转发。
        /// </summary>
        private void OnBusConnectionStateChanged(object? sender, EventArgs e)
        {
            try
            {
                var falconState = _bus?.ConnectionState ?? BusConnectionState.Closed;
                var newStatus = MapFalconState(falconState);
                SetStatus(newStatus);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "网关 {Name} 状态变更回调异常", Name);
            }
        }

        /// <summary>
        /// 将 Falcon SDK BusConnectionState 映射为 GatewayStatus。
        /// </summary>
        private static GatewayStatus MapFalconState(BusConnectionState state)
        {
            return state switch
            {
                BusConnectionState.Connected => GatewayStatus.Connected,
                _ => GatewayStatus.Disconnected
            };
        }

        /// <summary>
        /// 线程安全地设置网关状态并触发事件。
        /// </summary>
        /// <param name="newStatus">新状态</param>
        private void SetStatus(GatewayStatus newStatus)
        {
            GatewayStatus oldStatus;
            lock (_statusLock)
            {
                if (_status == newStatus) return;
                oldStatus = _status;
                _status = newStatus;
            }

            _logger?.LogDebug("网关 {Name} 状态变更: {Old} → {New}", Name, oldStatus, newStatus);

            try
            {
                OnStateChanged?.Invoke(this, new GatewayStateEventArgs(Id, Name, oldStatus, newStatus));
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "网关 {Name} 状态变更事件触发异常", Name);
            }
        }

        /// <summary>
        /// 清理 KnxBus 引用。
        /// </summary>
        private void CleanupBus()
        {
            _bus = null;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            try
            {
                if (_bus != null)
                {
                    UnregisterBusEvents();
                    _bus.Dispose();
                }
            }
            catch { /* 忽略销毁异常 */ }
            finally
            {
                _bus = null;
            }
        }
    }
}
