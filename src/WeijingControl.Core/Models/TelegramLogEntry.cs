using System;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// KNX 报文日志条目 — 记录每一条 KNX 总线报文的详细信息，用于写入 InfluxDB。
    /// </summary>
    public class TelegramLogEntry
    {
        /// <summary>记录时间戳（UTC）</summary>
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        /// <summary>报文方向："in"（接收）或 "out"（发送）</summary>
        public string Direction { get; set; } = "in";

        /// <summary>源物理地址（如 "1.1.1"）</summary>
        public string SourceAddress { get; set; } = string.Empty;

        /// <summary>目标组地址（如 "1/1/1"）</summary>
        public string DestinationAddress { get; set; } = string.Empty;

        /// <summary>DPT 类型（如 "DPT 1.001 (Switch)"）</summary>
        public string DptType { get; set; } = string.Empty;

        /// <summary>原始数据（HEX 字符串，如 "01"）</summary>
        public string RawData { get; set; } = string.Empty;

        /// <summary>解码后的可读值（如 "On (1)"）</summary>
        public string DecodedValue { get; set; } = string.Empty;

        /// <summary>来源网关 ID</summary>
        public string GatewayId { get; set; } = string.Empty;

        /// <summary>关联设备点位名称（可空）</summary>
        public string PointName { get; set; } = string.Empty;
    }
}
