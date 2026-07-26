using System;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// 通用日志记录模型 — 用于系统运行日志的统一数据结构。
    /// </summary>
    public class LogRecord
    {
        /// <summary>唯一标识</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>记录时间</summary>
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        /// <summary>日志级别（Debug/Info/Warning/Error/Fatal）</summary>
        public string Level { get; set; } = "Info";

        /// <summary>日志来源（模块/类名）</summary>
        public string Source { get; set; } = string.Empty;

        /// <summary>日志消息</summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>详细信息（异常堆栈等）</summary>
        public string Detail { get; set; } = string.Empty;
    }
}
