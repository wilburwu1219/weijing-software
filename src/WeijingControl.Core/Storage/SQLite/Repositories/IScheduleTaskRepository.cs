using System.Collections.Generic;
using System.Threading.Tasks;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 定时任务仓储接口。
    /// </summary>
    public interface IScheduleTaskRepository : IRepository<ScheduleTaskEntity>
    {
        /// <summary>获取所有启用的定时任务</summary>
        Task<List<ScheduleTaskEntity>> GetEnabledTasksAsync();

        /// <summary>根据触发类型获取任务列表</summary>
        Task<List<ScheduleTaskEntity>> GetByTriggerTypeAsync(string triggerType);
    }
}
