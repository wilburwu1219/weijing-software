using System.Collections.Generic;
using System.Threading.Tasks;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 审计日志仓储接口。
    /// </summary>
    public interface IAuditLogRepository : IRepository<AuditLogEntity>
    {
        /// <summary>根据用户 ID 获取审计日志</summary>
        Task<List<AuditLogEntity>> GetByUserAsync(string userId);

        /// <summary>获取最近的审计日志</summary>
        Task<List<AuditLogEntity>> GetRecentAsync(int count);
    }
}
