using System;

namespace WeijingControl.Core.Storage.SQLite.Entities
{
    /// <summary>
    /// 审计日志实体 — 对应 audit_logs 表。
    /// </summary>
    public class AuditLogEntity
    {
        /// <summary>唯一标识（GUID）</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>操作用户 ID</summary>
        public string UserId { get; set; } = string.Empty;

        /// <summary>操作类型（如 "login", "control", "config_delete"）</summary>
        public string Action { get; set; } = string.Empty;

        /// <summary>操作目标</summary>
        public string Target { get; set; } = string.Empty;

        /// <summary>操作详情</summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>客户端 IP 地址</summary>
        public string IpAddress { get; set; } = string.Empty;

        /// <summary>操作时间（UTC ISO 8601 字符串）</summary>
        public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("o");
    }
}
