using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Knx;

namespace WeijingControl.Api.Hubs
{
    /// <summary>
    /// 设备状态推送 Hub — 实时向前端推送设备状态变更。
    /// 
    /// 路由：/hubs/status
    /// 
    /// 工作原理：
    /// 1. 客户端通过 SignalR 连接到 /hubs/status；
    /// 2. 客户端调用 Subscribe(groupAddress) 订阅特定组地址的状态更新；
    /// 3. 服务端订阅 GatewayEventBus.GroupMessageReceived 事件；
    /// 4. 当 KNX 总线有报文时，服务端通过 ReceiveStatusUpdate 方法推送给订阅的客户端。
    /// 
    /// 客户端可调用的方法：
    /// - Subscribe(groupAddress)  — 订阅组地址状态更新
    /// - Unsubscribe(groupAddress) — 取消订阅
    /// - SubscribeAll()           — 订阅所有组地址
    /// 
    /// 服务端推送到客户端的方法：
    /// - ReceiveStatusUpdate(payload) — 接收状态更新
    /// - ReceiveTelegram(payload)     — 接收报文日志
    /// </summary>
    public class StatusHub : Hub
    {
        private readonly GatewayEventBus _eventBus;
        private readonly ILogger<StatusHub> _logger;

        /// <summary>SignalR 组名前缀 — 用于按组地址分组</summary>
        private const string GroupPrefix = "addr_";

        /// <summary>全量订阅组名</summary>
        private const string AllGroup = "all_status";

        /// <summary>
        /// 构造设备状态推送 Hub。
        /// </summary>
        /// <param name="eventBus">网关事件总线（Singleton）。</param>
        /// <param name="logger">日志记录器。</param>
        public StatusHub(GatewayEventBus eventBus, ILogger<StatusHub> logger)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 客户端连接成功时调用 — 记录连接日志。
        /// </summary>
        public override Task OnConnectedAsync()
        {
            _logger.LogInformation("StatusHub 客户端已连接: ConnectionId={ConnectionId}", Context.ConnectionId);
            return base.OnConnectedAsync();
        }

        /// <summary>
        /// 客户端断开连接时调用 — 记录断开日志。
        /// </summary>
        /// <param name="exception">断开异常（可空）。</param>
        public override Task OnDisconnectedAsync(Exception? exception)
        {
            _logger.LogInformation("StatusHub 客户端已断开: ConnectionId={ConnectionId}", Context.ConnectionId);
            return base.OnDisconnectedAsync(exception);
        }

        /// <summary>
        /// 订阅特定组地址的状态更新。
        /// 客户端调用此方法后，将收到该组地址的状态变更推送。
        /// </summary>
        /// <param name="groupAddress">KNX 组地址（如 "1/1/1"）。</param>
        /// <returns>异步任务。</returns>
        public async Task Subscribe(string groupAddress)
        {
            if (string.IsNullOrWhiteSpace(groupAddress))
            {
                _logger.LogWarning("Subscribe 调用参数为空: ConnectionId={ConnectionId}", Context.ConnectionId);
                return;
            }

            var groupName = GroupPrefix + groupAddress.Replace("/", "_");
            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);

            _logger.LogDebug("客户端订阅组地址: ConnectionId={ConnectionId}, Address={Address}",
                Context.ConnectionId, groupAddress);
        }

        /// <summary>
        /// 取消订阅特定组地址的状态更新。
        /// </summary>
        /// <param name="groupAddress">KNX 组地址（如 "1/1/1"）。</param>
        /// <returns>异步任务。</returns>
        public async Task Unsubscribe(string groupAddress)
        {
            if (string.IsNullOrWhiteSpace(groupAddress))
            {
                return;
            }

            var groupName = GroupPrefix + groupAddress.Replace("/", "_");
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);

            _logger.LogDebug("客户端取消订阅组地址: ConnectionId={ConnectionId}, Address={Address}",
                Context.ConnectionId, groupAddress);
        }

        /// <summary>
        /// 订阅所有组地址的状态更新。
        /// 客户端调用此方法后，将收到所有组地址的状态变更推送。
        /// </summary>
        /// <returns>异步任务。</returns>
        public async Task SubscribeAll()
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, AllGroup);

            _logger.LogDebug("客户端订阅全量状态: ConnectionId={ConnectionId}", Context.ConnectionId);
        }

        /// <summary>
        /// 取消订阅所有组地址的状态更新。
        /// </summary>
        /// <returns>异步任务。</returns>
        public async Task UnsubscribeAll()
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, AllGroup);

            _logger.LogDebug("客户端取消全量订阅: ConnectionId={ConnectionId}", Context.ConnectionId);
        }

        /// <summary>
        /// 静态广播器 — 供外部服务（如 MqttBridge 或 GatewayEventBus 订阅器）
        /// 调用以向所有连接的客户端推送状态更新。
        /// 
        /// 此方法通过 IHubContext<StatusHub> 调用，不依赖 Hub 实例。
        /// </summary>
        /// <param name="hubContext">Hub 上下文（从 DI 获取）。</param>
        /// <param name="groupAddress">组地址。</param>
        /// <param name="value">当前值（解码后的字符串表示）。</param>
        /// <param name="gatewayId">来源网关 ID。</param>
        /// <param name="timestamp">时间戳。</param>
        public static async Task BroadcastStatusUpdate(
            IHubContext<StatusHub> hubContext,
            string groupAddress,
            string value,
            string gatewayId,
            DateTime timestamp)
        {
            if (string.IsNullOrEmpty(groupAddress))
            {
                return;
            }

            var payload = new
            {
                groupAddress = groupAddress,
                value = value,
                gatewayId = gatewayId,
                timestamp = timestamp
            };

            // 推送给订阅了该组地址的客户端
            var groupName = GroupPrefix + groupAddress.Replace("/", "_");
            await hubContext.Clients.Group(groupName).SendAsync("ReceiveStatusUpdate", payload);

            // 推送给全量订阅的客户端
            await hubContext.Clients.Group(AllGroup).SendAsync("ReceiveStatusUpdate", payload);
        }

        /// <summary>
        /// 静态广播器 — 向所有连接的客户端推送报文日志。
        /// </summary>
        /// <param name="hubContext">Hub 上下文（从 DI 获取）。</param>
        /// <param name="gatewayId">来源网关 ID。</param>
        /// <param name="sourceAddress">源物理地址。</param>
        /// <param name="destinationAddress">目标组地址。</param>
        /// <param name="eventType">报文类型（Write/Read/Response）。</param>
        /// <param name="dataHex">报文数据（十六进制字符串）。</param>
        /// <param name="timestamp">时间戳。</param>
        public static async Task BroadcastTelegram(
            IHubContext<StatusHub> hubContext,
            string gatewayId,
            string sourceAddress,
            string destinationAddress,
            string eventType,
            string dataHex,
            DateTime timestamp)
        {
            var payload = new
            {
                gatewayId = gatewayId,
                sourceAddress = sourceAddress,
                destinationAddress = destinationAddress,
                eventType = eventType,
                data = dataHex,
                timestamp = timestamp
            };

            await hubContext.Clients.Group(AllGroup).SendAsync("ReceiveTelegram", payload);
        }
    }
}
