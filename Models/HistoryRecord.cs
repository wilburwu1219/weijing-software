using System;

using DeviceType = WeijingControl.Core.Models.DeviceType;
namespace KnxDebugger.Models
{
    /// <summary>
    /// 历史记录 — 记录设备状态变更事件，按天存储到 JSON 文件。
    /// </summary>
    public class HistoryRecord
    {
        /// <summary>时间戳 "yyyy-MM-dd HH:mm:ss"</summary>
        public string Timestamp { get; set; } = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        /// <summary>设备点位名称</summary>
        public string PointName { get; set; } = string.Empty;

        /// <summary>组地址</summary>
        public string GroupAddress { get; set; } = string.Empty;

        /// <summary>解码后的可读值</summary>
        public string Value { get; set; } = string.Empty;

        /// <summary>DPT 类型</summary>
        public string DptType { get; set; } = string.Empty;

        /// <summary>设备类型</summary>
        public string DeviceType { get; set; } = string.Empty;
    }
}
