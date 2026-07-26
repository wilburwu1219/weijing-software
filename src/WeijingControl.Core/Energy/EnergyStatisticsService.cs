using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.InfluxDb;
using WeijingControl.Core.InfluxDb.MeasurementSchemas;
using WeijingControl.Core.Models;
using WeijingControl.Core.Storage;

namespace WeijingControl.Core.Energy
{
    /// <summary>
    /// 能耗统计服务 — 基于 InfluxDB Flux 聚合查询提供日/月/年能耗统计。
    /// 使用 aggregateWindow / sum / mean 等 Flux 函数进行时序聚合。
    /// </summary>
    public class EnergyStatisticsService
    {
        private readonly InfluxDbQueryService _queryService;
        private readonly ConfigService _configService;
        private readonly ILogger<EnergyStatisticsService>? _logger;

        /// <summary>
        /// 构造能耗统计服务。
        /// </summary>
        /// <param name="queryService">InfluxDB 查询服务。</param>
        /// <param name="configService">配置服务。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public EnergyStatisticsService(
            InfluxDbQueryService queryService,
            ConfigService configService,
            ILogger<EnergyStatisticsService>? logger = null)
        {
            _queryService = queryService ?? throw new ArgumentNullException(nameof(queryService));
            _configService = configService ?? throw new ArgumentNullException(nameof(configService));
            _logger = logger;
        }

        /// <summary>
        /// 获取指定日期的能耗总量。
        /// </summary>
        /// <param name="meterId">电表 ID（空表示全部电表）。</param>
        /// <param name="date">查询日期。</param>
        /// <returns>日能耗总量（kWh）。</returns>
        public async Task<double> GetDailyConsumptionAsync(string? meterId, DateTime date)
        {
            var from = date.Date;
            var to = from.AddDays(1);

            var records = await _queryService.QueryEnergyAggregated(from, to, meterId, "1h");
            var total = records.Sum(r => r.Value);

            _logger?.LogDebug("日能耗统计: Meter={Meter}, Date={Date}, Total={Total} kWh",
                meterId ?? "all", date.ToString("yyyy-MM-dd"), total);

            return total;
        }

        /// <summary>
        /// 获取指定月份的能耗总量。
        /// </summary>
        /// <param name="meterId">电表 ID（空表示全部）。</param>
        /// <param name="year">年份。</param>
        /// <param name="month">月份（1-12）。</param>
        /// <returns>月能耗总量（kWh）。</returns>
        public async Task<double> GetMonthlyConsumptionAsync(string? meterId, int year, int month)
        {
            var from = new DateTime(year, month, 1);
            var to = from.AddMonths(1);

            var records = await _queryService.QueryEnergyAggregated(from, to, meterId, "1d");
            var total = records.Sum(r => r.Value);

            _logger?.LogDebug("月能耗统计: Meter={Meter}, {Year}-{Month:D2}, Total={Total} kWh",
                meterId ?? "all", year, month, total);

            return total;
        }

        /// <summary>
        /// 获取指定年份的能耗总量。
        /// </summary>
        /// <param name="meterId">电表 ID（空表示全部）。</param>
        /// <param name="year">年份。</param>
        /// <returns>年能耗总量（kWh）。</returns>
        public async Task<double> GetYearlyConsumptionAsync(string? meterId, int year)
        {
            var from = new DateTime(year, 1, 1);
            var to = from.AddYears(1);

            var records = await _queryService.QueryEnergyAggregated(from, to, meterId, "1mo");
            var total = records.Sum(r => r.Value);

            _logger?.LogDebug("年能耗统计: Meter={Meter}, Year={Year}, Total={Total} kWh",
                meterId ?? "all", year, total);

            return total;
        }

        /// <summary>
        /// 获取历史能耗数据。
        /// </summary>
        /// <param name="meterId">电表 ID（空表示全部）。</param>
        /// <param name="from">开始时间。</param>
        /// <param name="to">结束时间。</param>
        /// <returns>能耗记录列表。</returns>
        public async Task<List<EnergyRecord>> GetHistoryAsync(string? meterId, DateTime from, DateTime to)
        {
            var records = await _queryService.QueryEnergy(from, to, meterId ?? string.Empty);

            _logger?.LogDebug("历史能耗查询: Meter={Meter}, {From} ~ {To}, Count={Count}",
                meterId ?? "all", from, to, records.Count);

            return records;
        }

        /// <summary>
        /// 获取分区域能耗统计。
        /// </summary>
        /// <param name="from">开始时间。</param>
        /// <param name="to">结束时间。</param>
        /// <returns>位置 → 能耗总量映射。</returns>
        public async Task<Dictionary<string, double>> GetLocationBreakdownAsync(DateTime from, DateTime to)
        {
            var records = await _queryService.QueryEnergy(from, to);

            var breakdown = records
                .GroupBy(r => r.Location)
                .ToDictionary(
                    g => g.Key,
                    g => g.Sum(r => r.Value));

            _logger?.LogDebug("分区域能耗: {Count} 个区域", breakdown.Count);

            return breakdown;
        }

        /// <summary>
        /// 获取峰值时段能耗（按小时聚合，返回能耗最高的时段）。
        /// </summary>
        /// <param name="meterId">电表 ID（空表示全部）。</param>
        /// <param name="date">查询日期。</param>
        /// <returns>(峰值小时, 能耗值) 元组。</returns>
        public async Task<(int peakHour, double peakValue)> GetPeakHourAsync(string? meterId, DateTime date)
        {
            var from = date.Date;
            var to = from.AddDays(1);

            var records = await _queryService.QueryEnergyAggregated(from, to, meterId, "1h");

            if (records.Count == 0)
            {
                return (0, 0);
            }

            var peak = records.OrderByDescending(r => r.Value).First();
            var peakHour = peak.Timestamp.Hour;

            _logger?.LogDebug("峰值时段: Meter={Meter}, Date={Date}, PeakHour={Hour}:00, Value={Value} kWh",
                meterId ?? "all", date.ToString("yyyy-MM-dd"), peakHour, peak.Value);

            return (peakHour, peak.Value);
        }

        // ═══════════════════════════════════════════════════════════════
        // T21 扩展方法 — 供 EnergyController API 调用，返回结构化统计对象。
        // 这些方法内部使用 QueryEnergy（支持 location 标签过滤）+ 内存聚合。
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 获取日能耗统计（按小时聚合）。
        /// 返回包含总能耗、逐时明细和峰值时段的结构化对象。
        /// </summary>
        /// <param name="date">查询日期。</param>
        /// <param name="location">位置过滤（空表示全部）。</param>
        /// <returns>日能耗统计对象。</returns>
        public async Task<object> GetDailyStatisticsAsync(DateTime date, string location)
        {
            var from = date.Date;
            var to = from.AddDays(1);

            var records = await _queryService.QueryEnergy(from, to, location ?? string.Empty);

            // 按小时聚合
            var hourly = records
                .GroupBy(r => r.Timestamp.Hour)
                .Select(g => new
                {
                    hour = g.Key,
                    label = $"{g.Key:00}:00",
                    value = Math.Round(g.Sum(r => r.Value), 2)
                })
                .OrderBy(x => x.hour)
                .ToList();

            var total = Math.Round(records.Sum(r => r.Value), 2);
            var peak = hourly.OrderByDescending(x => x.value).FirstOrDefault();

            return new
            {
                date = date.ToString("yyyy-MM-dd"),
                location = string.IsNullOrEmpty(location) ? "all" : location,
                totalKwh = total,
                hourlyBreakdown = hourly,
                peakHour = peak?.hour ?? 0,
                peakHourLabel = peak?.label ?? "00:00",
                peakValue = peak?.value ?? 0
            };
        }

        /// <summary>
        /// 获取月能耗统计（按日聚合）。
        /// 返回包含总能耗、日均能耗和逐日明细的结构化对象。
        /// </summary>
        /// <param name="year">年份。</param>
        /// <param name="month">月份（1-12）。</param>
        /// <param name="location">位置过滤（空表示全部）。</param>
        /// <returns>月能耗统计对象。</returns>
        public async Task<object> GetMonthlyStatisticsAsync(int year, int month, string location)
        {
            var from = new DateTime(year, month, 1);
            var to = from.AddMonths(1);
            var daysInMonth = DateTime.DaysInMonth(year, month);

            var records = await _queryService.QueryEnergy(from, to, location ?? string.Empty);

            // 按日聚合
            var daily = records
                .GroupBy(r => r.Timestamp.Day)
                .Select(g => new
                {
                    day = g.Key,
                    date = $"{year}-{month:D2}-{g.Key:D2}",
                    value = Math.Round(g.Sum(r => r.Value), 2)
                })
                .OrderBy(x => x.day)
                .ToList();

            var total = Math.Round(records.Sum(r => r.Value), 2);
            var avgDaily = daysInMonth > 0 ? Math.Round(total / daysInMonth, 2) : 0;
            var peakDay = daily.OrderByDescending(x => x.value).FirstOrDefault();

            return new
            {
                year = year,
                month = month,
                location = string.IsNullOrEmpty(location) ? "all" : location,
                totalKwh = total,
                averageDailyKwh = avgDaily,
                daysInMonth = daysInMonth,
                dailyBreakdown = daily,
                peakDay = peakDay?.day ?? 0,
                peakDayDate = peakDay?.date ?? string.Empty,
                peakDayValue = peakDay?.value ?? 0
            };
        }

        /// <summary>
        /// 获取年能耗统计（按月聚合）。
        /// 返回包含总能耗、月均能耗和逐月明细的结构化对象。
        /// </summary>
        /// <param name="year">年份。</param>
        /// <param name="location">位置过滤（空表示全部）。</param>
        /// <returns>年能耗统计对象。</returns>
        public async Task<object> GetYearlyStatisticsAsync(int year, string location)
        {
            var from = new DateTime(year, 1, 1);
            var to = from.AddYears(1);

            var records = await _queryService.QueryEnergy(from, to, location ?? string.Empty);

            // 按月聚合
            var monthly = records
                .GroupBy(r => r.Timestamp.Month)
                .Select(g => new
                {
                    month = g.Key,
                    label = $"{year}-{g.Key:D2}",
                    value = Math.Round(g.Sum(r => r.Value), 2)
                })
                .OrderBy(x => x.month)
                .ToList();

            var total = Math.Round(records.Sum(r => r.Value), 2);
            var avgMonthly = Math.Round(total / 12, 2);
            var peakMonth = monthly.OrderByDescending(x => x.value).FirstOrDefault();

            return new
            {
                year = year,
                location = string.IsNullOrEmpty(location) ? "all" : location,
                totalKwh = total,
                averageMonthlyKwh = avgMonthly,
                monthlyBreakdown = monthly,
                peakMonth = peakMonth?.month ?? 0,
                peakMonthLabel = peakMonth?.label ?? string.Empty,
                peakMonthValue = peakMonth?.value ?? 0
            };
        }

        /// <summary>
        /// 获取峰值时段分析（按小时排序，返回能耗最高的时段）。
        /// </summary>
        /// <param name="date">查询日期。</param>
        /// <param name="location">位置过滤（空表示全部）。</param>
        /// <returns>峰值时段分析对象。</returns>
        public async Task<object> GetPeakHoursAsync(DateTime date, string location)
        {
            var from = date.Date;
            var to = from.AddDays(1);

            var records = await _queryService.QueryEnergy(from, to, location ?? string.Empty);

            // 按小时聚合并按能耗降序排序
            var hourlySorted = records
                .GroupBy(r => r.Timestamp.Hour)
                .Select(g => new
                {
                    hour = g.Key,
                    label = $"{g.Key:00}:00 - {(g.Key + 1) % 24:00}:00",
                    value = Math.Round(g.Sum(r => r.Value), 2),
                    percentage = 0.0 // 在下面计算
                })
                .OrderByDescending(x => x.value)
                .ToList();

            var total = records.Sum(r => r.Value);

            // 计算百分比
            var hourlyWithPercentage = hourlySorted.Select(x => new
            {
                hour = x.hour,
                label = x.label,
                value = x.value,
                percentage = total > 0 ? Math.Round(x.value / total * 100, 1) : 0
            }).ToList();

            var peak = hourlyWithPercentage.FirstOrDefault();

            return new
            {
                date = date.ToString("yyyy-MM-dd"),
                location = string.IsNullOrEmpty(location) ? "all" : location,
                totalKwh = Math.Round(total, 2),
                peakHour = peak?.hour ?? 0,
                peakHourLabel = peak?.label ?? "00:00",
                peakValue = peak?.value ?? 0,
                peakPercentage = peak?.percentage ?? 0,
                hourlyRanking = hourlyWithPercentage
            };
        }

        /// <summary>
        /// 获取分区域能耗对比（指定日期内各区域能耗占比）。
        /// </summary>
        /// <param name="date">查询日期。</param>
        /// <returns>分区域能耗列表（按能耗降序）。</returns>
        public async Task<object> GetByLocationAsync(DateTime date)
        {
            var from = date.Date;
            var to = from.AddDays(1);

            var records = await _queryService.QueryEnergy(from, to);

            var total = records.Sum(r => r.Value);

            var locationBreakdown = records
                .GroupBy(r => string.IsNullOrEmpty(r.Location) ? "unknown" : r.Location)
                .Select(g => new
                {
                    location = g.Key,
                    totalKwh = Math.Round(g.Sum(r => r.Value), 2),
                    percentage = total > 0 ? Math.Round(g.Sum(r => r.Value) / total * 100, 1) : 0,
                    recordCount = g.Count()
                })
                .OrderByDescending(x => x.totalKwh)
                .ToList();

            return new
            {
                date = date.ToString("yyyy-MM-dd"),
                totalKwh = Math.Round(total, 2),
                locationCount = locationBreakdown.Count,
                locations = locationBreakdown
            };
        }
    }
}
