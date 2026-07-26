using System.Collections.Generic;
using System.Threading.Tasks;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 通用仓储接口 — 定义基础的 CRUD 操作。
    /// 所有专用仓储接口继承此接口。
    /// </summary>
    /// <typeparam name="T">实体类型</typeparam>
    public interface IRepository<T> where T : class
    {
        /// <summary>根据 ID 获取实体</summary>
        Task<T?> GetByIdAsync(string id);

        /// <summary>获取全部实体</summary>
        Task<List<T>> GetAllAsync();

        /// <summary>添加实体</summary>
        Task AddAsync(T entity);

        /// <summary>更新实体</summary>
        Task UpdateAsync(T entity);

        /// <summary>删除实体</summary>
        Task DeleteAsync(string id);

        /// <summary>保存变更</summary>
        Task SaveChangesAsync();
    }
}
