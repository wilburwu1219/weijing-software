using System;
using WeijingControl.Core.Models.Enums;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// 网关状态变更事件参数。
    /// 当网关连接状态发生变化时（如 Connected → Disconnected → Reconnecting）触发。
    /// </summary>
    public class GatewayStateEventArgs : EventArgs
    {
        /// <summary>网关唯一标识</summary>
        public string GatewayId { get; }

        /// <summary>网关显示名称</summary>
        public string GatewayName { get; }

        /// <summary>变更前状态</summary>
        public GatewayStatus OldStatus { get; }

        /// <summary>变更后状态</summary>
        public GatewayStatus NewStatus { get; }

        /// <summary>状态变更时间（UTC）</summary>
        public DateTime Timestamp { get; } = DateTime.UtcNow;

        /// <summary>
        /// 构造网关状态变更事件参数。
        /// </summary>
        /// <param name="gatewayId">网关 ID</param>
        /// <param name="gatewayName">网关名称</param>
        /// <param name="oldStatus">变更前状态</param>
        /// <param name="newStatus">变更后状态</param>
        public GatewayStateEventArgs(string gatewayId, string gatewayName,
            GatewayStatus oldStatus, GatewayStatus newStatus)
        {
            GatewayId = gatewayId ?? string.Empty;
            GatewayName = gatewayName ?? string.Empty;
            OldStatus = oldStatus;
            NewStatus = newStatus;
        }
    }
}
