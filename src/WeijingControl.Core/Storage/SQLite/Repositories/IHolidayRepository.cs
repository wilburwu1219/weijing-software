using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 节假日仓储接口。
    /// </summary>
    public interface IHolidayRepository : IRepository<HolidayEntity>
    {
        /// <summary>按日期范围获取节假日</summary>
        Task<List<HolidayEntity>> GetByDateRangeAsync(DateTime start, DateTime end);

        /// <summary>获取指定年份的节假日</summary>
        Task<List<HolidayEntity>> GetByYearAsync(int year);
    }
}
