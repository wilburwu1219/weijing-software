using System;

namespace KnxDebugger.Models
{
    /// <summary>
    /// 总线监测日志条目
    /// </summary>
    public class BusLogEntry
    {
        public string Timestamp { get; set; } = DateTime.Now.ToString("HH:mm:ss.fff");
        public string Source { get; set; } = "";
        public string Destination { get; set; } = "";
        public string EventType { get; set; } = "";
        public string Value { get; set; } = "";
        public string Dpt { get; set; } = "";
        public string Priority { get; set; } = "";
        public string HopCount { get; set; } = "";
        public string RawHex { get; set; } = "";
    }
}
