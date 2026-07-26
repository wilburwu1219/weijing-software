using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Quartz.Impl.Calendar;
using WeijingControl.Core.Models;
using WeijingControl.Core.Storage.SQLite.Repositories;

namespace WeijingControl.Core.Scheduling
{
    /// <summary>
    /// 节假日日历提供者 — 从 SQLite 加载节假日数据，构建 Quartz IHolidayCalendar。
    /// 用于定时任务的节假日排除/特殊处理。
    /// </summary>
    public class HolidayCalendarProvider
    {
        private readonly IHolidayRepository _holidayRepository;
        private readonly ILogger<HolidayCalendarProvider>? _logger;

        /// <summary>年份 → 节假日日历缓存</summary>
        private readonly Dictionary<int, HolidayCalendar> _calendarCache = new();

        /// <summary>年份 → 节假日日期集合缓存（快速查找）</summary>
        private readonly Dictionary<int, HashSet<DateTime>> _holidayDateCache = new();

        /// <summary>
        /// 构造节假日日历提供者。
        /// </summary>
        /// <param name="holidayRepository">节假日仓储。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public HolidayCalendarProvider(
            IHolidayRepository holidayRepository,
            ILogger<HolidayCalendarProvider>? logger = null)
        {
            _holidayRepository = holidayRepository ?? throw new ArgumentNullException(nameof(holidayRepository));
            _logger = logger;
        }

        /// <summary>
        /// 获取指定年份的 Quartz 节假日日历。
        /// 从 SQLite 加载节假日列表，将每个 Holiday.Date 添加到 calendar.ExcludedDates。
        /// </summary>
        /// <param name="year">年份。</param>
        /// <returns>Quartz HolidayCalendar 实例。</returns>
        public async Task<HolidayCalendar> GetHolidayCalendarAsync(int year)
        {
            // 检查缓存
            if (_calendarCache.TryGetValue(year, out var cached))
            {
                return cached;
            }

            _logger?.LogDebug("加载 {Year} 年节假日日历", year);

            var calendar = new HolidayCalendar();
            var holidays = await _holidayRepository.GetByYearAsync(year);

            var dateSet = new HashSet<DateTime>();

            foreach (var holiday in holidays)
            {
                // HolidayEntity.Date 存储为 string，需要解析
                if (DateTime.TryParse(holiday.Date, out var date))
                {
                    var dateOnly = date.Date;
                    calendar.AddExcludedDate(dateOnly);
                    dateSet.Add(dateOnly);

                    _logger?.LogDebug("排除日期: {Date} ({Name})", dateOnly.ToString("yyyy-MM-dd"), holiday.Name);
                }
            }

            // 缓存
            _calendarCache[year] = calendar;
            _holidayDateCache[year] = dateSet;

            _logger?.LogInformation("已加载 {Year} 年节假日日历，共 {Count} 天",
                year, dateSet.Count);

            return calendar;
        }

        /// <summary>
        /// 刷新指定年份的日历缓存。
        /// 当节假日配置变更后调用。
        /// </summary>
        /// <param name="year">年份。</param>
        /// <returns>刷新任务。</returns>
        public async Task RefreshCalendarAsync(int year)
        {
            _calendarCache.Remove(year);
            _holidayDateCache.Remove(year);

            await GetHolidayCalendarAsync(year);

            _logger?.LogInformation("已刷新 {Year} 年节假日日历缓存", year);
        }

        /// <summary>
        /// 快速判断指定日期是否为节假日。
        /// </summary>
        /// <param name="date">待检查的日期。</param>
        /// <returns>是节假日返回 true。</returns>
        public bool IsHoliday(DateTime date)
        {
            var year = date.Year;
            var dateOnly = date.Date;

            if (_holidayDateCache.TryGetValue(year, out var dateSet))
            {
                return dateSet.Contains(dateOnly);
            }

            // 缓存中没有，同步加载（降级处理）
            // 实际使用时应先调用 GetHolidayCalendarAsync 预加载
            return false;
        }

        /// <summary>
        /// 判断指定日期是否为工作日（周一至周五且非节假日）。
        /// </summary>
        /// <param name="date">待检查的日期。</param>
        /// <returns>是工作日返回 true。</returns>
        public bool IsWorkday(DateTime date)
        {
            var dayOfWeek = date.DayOfWeek;
            if (dayOfWeek == DayOfWeek.Saturday || dayOfWeek == DayOfWeek.Sunday)
            {
                return false;
            }

            return !IsHoliday(date);
        }

        /// <summary>
        /// 获取指定日期之后的下一个工作日。
        /// 用于 HolidayMode.ShiftToWorkday（节假日顺延到工作日）。
        /// </summary>
        /// <param name="date">原始日期。</param>
        /// <returns>下一个工作日。</returns>
        public DateTime GetNextWorkday(DateTime date)
        {
            var next = date.AddDays(1);
            while (!IsWorkday(next))
            {
                next = next.AddDays(1);
            }
            return next;
        }

        /// <summary>
        /// 清除所有缓存。
        /// </summary>
        public void ClearCache()
        {
            _calendarCache.Clear();
            _holidayDateCache.Clear();
        }
    }
}
