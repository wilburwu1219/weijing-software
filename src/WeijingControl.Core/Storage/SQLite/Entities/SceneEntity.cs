using System;

namespace WeijingControl.Core.Storage.SQLite.Entities
{
    /// <summary>
    /// 场景实体 — 对应 scenes 表。
    /// </summary>
    public class SceneEntity
    {
        /// <summary>唯一标识（GUID）</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>场景名称</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>场景描述</summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>触发来源："Manual", "Hardware", "Software", "Schedule"</summary>
        public string TriggerSource { get; set; } = "Manual";

        /// <summary>是否启用</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>创建者</summary>
        public string Creator { get; set; } = "admin";

        /// <summary>创建时间（UTC ISO 8601 字符串）</summary>
        public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("o");
    }
}
