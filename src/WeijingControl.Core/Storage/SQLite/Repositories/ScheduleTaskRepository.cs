using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 定时任务仓储实现。
    /// </summary>
    public class ScheduleTaskRepository : Repository<ScheduleTaskEntity>, IScheduleTaskRepository
    {
        /// <summary>
        /// 构造函数。
        /// </summary>
        /// <param name="context">数据库上下文。</param>
        public ScheduleTaskRepository(AppDbContext context) : base(context)
        {
        }

        /// <inheritdoc/>
        public async Task<List<ScheduleTaskEntity>> GetEnabledTasksAsync()
        {
            return await _context.ScheduleTasks
                .AsNoTracking()
                .Where(t => t.Enabled)
                .OrderBy(t => t.Name)
                .ToListAsync();
        }

        /// <inheritdoc/>
        public async Task<List<ScheduleTaskEntity>> GetByTriggerTypeAsync(string triggerType)
        {
            return await _context.ScheduleTasks
                .AsNoTracking()
                .Where(t => t.TriggerType == triggerType)
                .OrderBy(t => t.Name)
                .ToListAsync();
        }
    }
}
