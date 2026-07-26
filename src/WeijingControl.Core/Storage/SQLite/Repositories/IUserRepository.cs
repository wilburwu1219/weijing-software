using System.Collections.Generic;
using System.Threading.Tasks;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 用户仓储接口 — 扩展用户专用查询方法。
    /// </summary>
    public interface IUserRepository : IRepository<UserEntity>
    {
        /// <summary>根据用户名获取用户</summary>
        Task<UserEntity?> GetByUsernameAsync(string username);

        /// <summary>根据角色 ID 获取用户列表</summary>
        Task<List<UserEntity>> GetByRoleAsync(string roleId);
    }
}
