using System;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// 审计日志模型 — 记录用户操作行为，用于安全审计和合规追溯。
    /// </summary>
    public class AuditLog
    {
        /// <summary>唯一标识（自增或 GUID）</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>操作用户 ID</summary>
        public string UserId { get; set; } = string.Empty;

        /// <summary>操作类型（如 "login", "control", "config_delete"）</summary>
        public string Action { get; set; } = string.Empty;

        /// <summary>操作目标（如设备 ID、场景 ID 等）</summary>
        public string Target { get; set; } = string.Empty;

        /// <summary>操作详情</summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>客户端 IP 地址</summary>
        public string IpAddress { get; set; } = string.Empty;

        /// <summary>操作时间（UTC）</summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
