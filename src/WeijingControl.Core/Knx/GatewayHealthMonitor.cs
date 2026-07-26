using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Models.Enums;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// 网关健康监控器 — 定期检测所有网关的连接状态，
    /// 发现离线网关时自动触发重连（指数退避策略）。
    /// </summary>
    public class GatewayHealthMonitor : IDisposable
    {
        private readonly ILogger<GatewayHealthMonitor>? _logger;
        private readonly ConcurrentDictionary<string, GatewayHealthState> _healthStates = new();
        private Timer? _monitorTimer;
        private readonly int _checkIntervalSec;
        private readonly int _maxReconnectAttempts;
        private volatile bool _disposed;

        /// <summary>
        /// 构造健康监控器。
        /// </summary>
        /// <param name="checkIntervalSec">检测间隔（秒，默认 30）</param>
        /// <param name="maxReconnectAttempts">最大重连次数（默认 10）</param>
        /// <param name="logger">日志记录器</param>
        public GatewayHealthMonitor(
            int checkIntervalSec = 30,
            int maxReconnectAttempts = 10,
            ILogger<GatewayHealthMonitor>? logger = null)
        {
            _checkIntervalSec = checkIntervalSec;
            _maxReconnectAttempts = maxReconnectAttempts;
            _logger = logger;
        }

        /// <summary>
        /// 注册网关到健康监控。
        /// </summary>
        /// <param name="gateway">要监控的网关</param>
        public void RegisterGateway(IKnxGateway gateway)
        {
            var state = new GatewayHealthState
            {
                GatewayId = gateway.Id,
                GatewayName = gateway.Name,
                LastCheckTime = DateTime.UtcNow,
                LastHeartbeat = gateway.LastHeartbeat,
                ConsecutiveFailures = 0,
                ReconnectAttempts = 0,
                IsReconnecting = false
            };
            _healthStates[gateway.Id] = state;
        }

        /// <summary>
        /// 从健康监控中移除网关。
        /// </summary>
        /// <param name="gatewayId">网关 ID</param>
        public void UnregisterGateway(string gatewayId)
        {
            _healthStates.TryRemove(gatewayId, out _);
        }

        /// <summary>
        /// 启动健康监控定时器。
        /// </summary>
        public void Start()
        {
            _monitorTimer ??= new Timer(
                async _ => await CheckAllHealthAsync(),
                null,
                TimeSpan.FromSeconds(_checkIntervalSec),
                TimeSpan.FromSeconds(_checkIntervalSec));

            _logger?.LogInformation("网关健康监控已启动，检测间隔 {Interval}秒", _checkIntervalSec);
        }

        /// <summary>
        /// 停止健康监控。
        /// </summary>
        public void Stop()
        {
            _monitorTimer?.Dispose();
            _monitorTimer = null;
            _logger?.LogInformation("网关健康监控已停止");
        }

        /// <summary>
        /// 检查所有注册网关的健康状态。
        /// </summary>
        private async Task CheckAllHealthAsync()
        {
            if (_disposed) return;

            foreach (var kvp in _healthStates)
            {
                var state = kvp.Value;
                if (state.IsReconnecting) continue;

                try
                {
                    // 检查心跳是否超时
                    var heartbeatAge = DateTime.UtcNow - state.LastHeartbeat;
                    var maxAge = TimeSpan.FromSeconds(_checkIntervalSec * 3);

                    if (heartbeatAge > maxAge)
                    {
                        _logger?.LogWarning(
                            "网关 {Name}({Id}) 心跳超时 ({Age}秒)，触发重连",
                            state.GatewayName, state.GatewayId, heartbeatAge.TotalSeconds);

                        state.IsReconnecting = true;
                        _ = Task.Run(() => ReconnectWithBackoffAsync(state));
                    }
                    else
                    {
                        state.ConsecutiveFailures = 0;
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "健康检查异常: 网关 {Id}", state.GatewayId);
                }
            }
        }

        /// <summary>
        /// 使用指数退避策略重连网关。
        /// 退避间隔：5s, 10s, 20s, 40s, 80s, 160s, 300s(上限)
        /// </summary>
        private async Task ReconnectWithBackoffAsync(GatewayHealthState state)
        {
            for (int attempt = 1; attempt <= _maxReconnectAttempts; attempt++)
            {
                if (_disposed) return;

                try
                {
                    _logger?.LogInformation(
                        "网关 {Name} 重连尝试 {Attempt}/{Max}",
                        state.GatewayName, attempt, _maxReconnectAttempts);

                    // 查找网关实例（通过注册的回调）
                    var gateway = ResolveGateway?.Invoke(state.GatewayId);
                    if (gateway == null)
                    {
                        _logger?.LogWarning("无法找到网关 {Id}，跳过重连", state.GatewayId);
                        break;
                    }

                    bool success = await gateway.ReconnectAsync();
                    if (success)
                    {
                        state.ConsecutiveFailures = 0;
                        state.ReconnectAttempts = 0;
                        state.IsReconnecting = false;
                        _logger?.LogInformation("网关 {Name} 重连成功", state.GatewayName);
                        return;
                    }

                    state.ReconnectAttempts = attempt;
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "网关 {Name} 重连异常 (尝试 {Attempt})",
                        state.GatewayName, attempt);
                }

                // 指数退避：5s * 2^(attempt-1)，上限 300s
                int delaySec = Math.Min(5 * (int)Math.Pow(2, attempt - 1), 300);
                await Task.Delay(TimeSpan.FromSeconds(delaySec));
            }

            // 达到最大重连次数仍未成功
            state.IsReconnecting = false;
            state.ConsecutiveFailures = _maxReconnectAttempts;
            _logger?.LogError("网关 {Name} 重连失败，已达最大尝试次数 {Max}",
                state.GatewayName, _maxReconnectAttempts);
        }

        /// <summary>
        /// 更新网关心跳时间戳（由 GatewayManager 在收到报文时调用）。
        /// </summary>
        /// <param name="gatewayId">网关 ID</param>
        public void UpdateHeartbeat(string gatewayId)
        {
            if (_healthStates.TryGetValue(gatewayId, out var state))
            {
                state.LastHeartbeat = DateTime.UtcNow;
                state.ConsecutiveFailures = 0;
            }
        }

        /// <summary>
        /// 获取所有网关的健康状态快照。
        /// </summary>
        public IReadOnlyDictionary<string, GatewayHealthState> GetHealthStates()
        {
            return _healthStates;
        }

        /// <summary>
        /// 网关实例解析回调（由 GatewayManager 设置）。
        /// </summary>
        public Func<string, IKnxGateway?>? ResolveGateway { get; set; }

        /// <summary>
        /// 网关健康状态数据。
        /// </summary>
        public class GatewayHealthState
        {
            /// <summary>网关 ID</summary>
            public string GatewayId { get; set; } = string.Empty;

            /// <summary>网关名称</summary>
            public string GatewayName { get; set; } = string.Empty;

            /// <summary>最后检测时间</summary>
            public DateTime LastCheckTime { get; set; }

            /// <summary>最后心跳时间</summary>
            public DateTime LastHeartbeat { get; set; }

            /// <summary>连续失败次数</summary>
            public int ConsecutiveFailures { get; set; }

            /// <summary>重连尝试次数</summary>
            public int ReconnectAttempts { get; set; }

            /// <summary>是否正在重连中</summary>
            public bool IsReconnecting { get; set; }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Stop();
        }
    }
}
