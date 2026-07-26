namespace WeijingControl.Core.Storage.SQLite.Entities
{
    /// <summary>
    /// 角色实体 — 对应 roles 表。
    /// </summary>
    public class RoleEntity
    {
        /// <summary>唯一标识</summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>角色名称</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>权限级别：0=管理员, 1=操作员, 2=访客</summary>
        public int Level { get; set; } = 2;

        /// <summary>角色描述</summary>
        public string Description { get; set; } = string.Empty;
    }
}
