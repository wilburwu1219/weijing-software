using System;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// KNX 组地址报文事件参数。
    /// 当网关接收到 KNX 总线报文时触发，携带解码后的通用信息（不暴露 Falcon SDK 类型）。
    /// </summary>
    public class GroupMessageEventArgs : EventArgs
    {
        /// <summary>来源网关 ID</summary>
        public string GatewayId { get; }

        /// <summary>目标组地址（如 "1/1/1"）</summary>
        public string DestinationAddress { get; }

        /// <summary>源物理地址（如 "1.1.1"）</summary>
        public string SourceAddress { get; }

        /// <summary>原始报文数据（字节数组）</summary>
        public byte[] Data { get; }

        /// <summary>报文事件类型（"Write" / "Read" / "Response"）</summary>
        public string EventType { get; }

        /// <summary>消息优先级（"low" / "high" / "alarm" / "system"）</summary>
        public string Priority { get; }

        /// <summary>报文接收时间（UTC）</summary>
        public DateTime Timestamp { get; } = DateTime.UtcNow;

        /// <summary>
        /// 构造组地址报文事件参数。
        /// </summary>
        /// <param name="gatewayId">来源网关 ID</param>
        /// <param name="destinationAddress">目标组地址</param>
        /// <param name="sourceAddress">源物理地址</param>
        /// <param name="data">原始报文数据</param>
        /// <param name="eventType">事件类型</param>
        /// <param name="priority">消息优先级</param>
        public GroupMessageEventArgs(string gatewayId, string destinationAddress,
            string sourceAddress, byte[] data, string eventType = "Write", string priority = "low")
        {
            GatewayId = gatewayId ?? string.Empty;
            DestinationAddress = destinationAddress ?? string.Empty;
            SourceAddress = sourceAddress ?? string.Empty;
            Data = data ?? Array.Empty<byte>();
            EventType = eventType ?? "Write";
            Priority = priority ?? "low";
        }
    }
}
