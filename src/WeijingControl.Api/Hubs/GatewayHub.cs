using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models.Enums;

namespace WeijingControl.Api.Hubs
{
    /// <summary>
    /// 网关状态推送 Hub — 实时向前端推送网关连接状态变更。
    /// 
    /// 路由：/hubs/gateway
    /// 
    /// 工作原理：
    /// 1. 客户端通过 SignalR 连接到 /hubs/gateway；
    /// 2. 客户端调用 Subscribe(gatewayId) 订阅特定网关的状态变更；
    /// 3. 服务端订阅 GatewayEventBus.GatewayStateChanged 事件；
    /// 4. 当网关状态变更时，服务端通过 ReceiveGatewayStatus 方法推送给订阅的客户端。
    /// 
    /// 客户端可调用的方法：
    /// - Subscribe(gatewayId)   — 订阅网关状态
    /// - Unsubscribe(gatewayId) — 取消订阅
    /// - SubscribeAll()         — 订阅所有网关状态
    /// 
    /// 服务端推送到客户端的方法：
    /// - ReceiveGatewayStatus(payload) — 接收网关状态变更
    /// </summary>
    public class GatewayHub : Hub
    {
        private readonly GatewayEventBus _eventBus;
        private readonly ILogger<GatewayHub> _logger;

        /// <summary>网关组名前缀</summary>
        private const string GatewayGroupPrefix = "gw_";

        /// <summary>全量订阅组名</summary>
        private const string AllGatewayGroup = "all_gateways";

        /// <summary>
        /// 构造网关状态推送 Hub。
        /// </summary>
        /// <param name="eventBus">网关事件总线（Singleton）。</param>
        /// <param name="logger">日志记录器。</param>
        public GatewayHub(GatewayEventBus eventBus, ILogger<GatewayHub> logger)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 客户端连接成功时调用。
        /// </summary>
        public override Task OnConnectedAsync()
        {
            _logger.LogInformation("GatewayHub 客户端已连接: ConnectionId={ConnectionId}", Context.ConnectionId);
            return base.OnConnectedAsync();
        }

        /// <summary>
        /// 客户端断开连接时调用。
        /// </summary>
        /// <param name="exception">断开异常（可空）。</param>
        public override Task OnDisconnectedAsync(Exception? exception)
        {
            _logger.LogInformation("GatewayHub 客户端已断开: ConnectionId={ConnectionId}", Context.ConnectionId);
            return base.OnDisconnectedAsync(exception);
        }

        /// <summary>
        /// 订阅特定网关的状态变更。
        /// </summary>
        /// <param name="gatewayId">网关 ID。</param>
        /// <returns>异步任务。</returns>
        public async Task Subscribe(string gatewayId)
        {
            if (string.IsNullOrWhiteSpace(gatewayId))
            {
                _logger.LogWarning("Subscribe 调用参数为空: ConnectionId={ConnectionId}", Context.ConnectionId);
                return;
            }

            var groupName = GatewayGroupPrefix + gatewayId;
            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);

            _logger.LogDebug("客户端订阅网关状态: ConnectionId={ConnectionId}, GatewayId={GatewayId}",
                Context.ConnectionId, gatewayId);
        }

        /// <summary>
        /// 取消订阅特定网关的状态变更。
        /// </summary>
        /// <param name="gatewayId">网关 ID。</param>
        /// <returns>异步任务。</returns>
        public async Task Unsubscribe(string gatewayId)
        {
            if (string.IsNullOrWhiteSpace(gatewayId))
            {
                return;
            }

            var groupName = GatewayGroupPrefix + gatewayId;
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);

            _logger.LogDebug("客户端取消订阅网关: ConnectionId={ConnectionId}, GatewayId={GatewayId}",
                Context.ConnectionId, gatewayId);
        }

        /// <summary>
        /// 订阅所有网关的状态变更。
        /// </summary>
        /// <returns>异步任务。</returns>
        public async Task SubscribeAll()
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, AllGatewayGroup);

            _logger.LogDebug("客户端订阅全量网关状态: ConnectionId={ConnectionId}", Context.ConnectionId);
        }

        /// <summary>
        /// 取消订阅所有网关的状态变更。
        /// </summary>
        /// <returns>异步任务。</returns>
        public async Task UnsubscribeAll()
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, AllGatewayGroup);

            _logger.LogDebug("客户端取消全量网关订阅: ConnectionId={ConnectionId}", Context.ConnectionId);
        }

        /// <summary>
        /// 静态广播器 — 供外部服务调用以向客户端推送网关状态变更。
        /// 
        /// 此方法通过 IHubContext<GatewayHub> 调用，不依赖 Hub 实例。
        /// </summary>
        /// <param name="hubContext">Hub 上下文（从 DI 获取）。</param>
        /// <param name="gatewayId">网关 ID。</param>
        /// <param name="gatewayName">网关显示名称。</param>
        /// <param name="oldStatus">变更前状态。</param>
        /// <param name="newStatus">变更后状态。</param>
        /// <param name="timestamp">状态变更时间。</param>
        public static async Task BroadcastGatewayStatus(
            IHubContext<GatewayHub> hubContext,
            string gatewayId,
            string gatewayName,
            GatewayStatus oldStatus,
            GatewayStatus newStatus,
            DateTime timestamp)
        {
            if (string.IsNullOrEmpty(gatewayId))
            {
                return;
            }

            var payload = new
            {
                gatewayId = gatewayId,
                gatewayName = gatewayName,
                oldStatus = oldStatus.ToString(),
                newStatus = newStatus.ToString(),
                timestamp = timestamp
            };

            // 推送给订阅了该网关的客户端
            var groupName = GatewayGroupPrefix + gatewayId;
            await hubContext.Clients.Group(groupName).SendAsync("ReceiveGatewayStatus", payload);

            // 推送给全量订阅的客户端
            await hubContext.Clients.Group(AllGatewayGroup).SendAsync("ReceiveGatewayStatus", payload);
        }
    }
}
