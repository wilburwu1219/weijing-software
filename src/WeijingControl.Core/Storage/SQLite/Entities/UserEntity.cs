using System;

namespace WeijingControl.Core.Storage.SQLite.Entities
{
    /// <summary>
    /// 用户实体 — 对应 users 表。
    /// </summary>
    public class UserEntity
    {
        /// <summary>唯一标识（GUID）</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>用户名（唯一）</summary>
        public string Username { get; set; } = string.Empty;

        /// <summary>BCrypt 密码哈希</summary>
        public string PasswordHash { get; set; } = string.Empty;

        /// <summary>关联角色 ID</summary>
        public string RoleId { get; set; } = string.Empty;

        /// <summary>区域限制（控制可见范围）</summary>
        public string AreaRestriction { get; set; } = string.Empty;

        /// <summary>联系电话</summary>
        public string Phone { get; set; } = string.Empty;

        /// <summary>账号创建时间（UTC ISO 8601 字符串）</summary>
        public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("o");

        /// <summary>最后登录时间（UTC ISO 8601 字符串，可空）</summary>
        public string LastLoginAt { get; set; } = string.Empty;
    }
}
