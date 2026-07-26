using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 节假日仓储实现。
    /// </summary>
    public class HolidayRepository : Repository<HolidayEntity>, IHolidayRepository
    {
        /// <summary>
        /// 构造函数。
        /// </summary>
        /// <param name="context">数据库上下文。</param>
        public HolidayRepository(AppDbContext context) : base(context)
        {
        }

        /// <inheritdoc/>
        public async Task<List<HolidayEntity>> GetByDateRangeAsync(DateTime start, DateTime end)
        {
            var startDate = start.ToString("yyyy-MM-dd");
            var endDate = end.ToString("yyyy-MM-dd");

            return await _context.Holidays
                .AsNoTracking()
                .Where(h => string.Compare(h.Date, startDate) >= 0
                          && string.Compare(h.Date, endDate) <= 0)
                .OrderBy(h => h.Date)
                .ToListAsync();
        }

        /// <inheritdoc/>
        public async Task<List<HolidayEntity>> GetByYearAsync(int year)
        {
            var yearPrefix = year.ToString() + "-";

            return await _context.Holidays
                .AsNoTracking()
                .Where(h => h.Date.StartsWith(yearPrefix))
                .OrderBy(h => h.Date)
                .ToListAsync();
        }
    }
}
