namespace WeijingControl.Core.Storage.SQLite.Entities
{
    /// <summary>
    /// 页面权限实体 — 对应 page_permissions 表。
    /// </summary>
    public class PagePermissionEntity
    {
        /// <summary>唯一标识（GUID）</summary>
        public string Id { get; set; } = System.Guid.NewGuid().ToString();

        /// <summary>关联角色 ID</summary>
        public string RoleId { get; set; } = string.Empty;

        /// <summary>页面标识键</summary>
        public string PageKey { get; set; } = string.Empty;

        /// <summary>是否可查看</summary>
        public bool CanView { get; set; } = false;

        /// <summary>是否可控制</summary>
        public bool CanControl { get; set; } = false;

        /// <summary>是否可配置</summary>
        public bool CanConfigure { get; set; } = false;
    }
}
