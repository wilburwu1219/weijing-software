using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace WeijingControl.Core.Energy
{
    /// <summary>
    /// 能耗报表生成器 — 基于 EnergyStatisticsService 生成 CSV 格式能耗报表。
    /// 日报/月报/年报含：时间范围、总能耗、峰值时段、分区域明细。
    /// </summary>
    public class EnergyReportGenerator
    {
        private readonly EnergyStatisticsService _statisticsService;
        private readonly ILogger<EnergyReportGenerator>? _logger;

        /// <summary>
        /// 构造报表生成器。
        /// </summary>
        /// <param name="statisticsService">能耗统计服务。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public EnergyReportGenerator(
            EnergyStatisticsService statisticsService,
            ILogger<EnergyReportGenerator>? logger = null)
        {
            _statisticsService = statisticsService ?? throw new ArgumentNullException(nameof(statisticsService));
            _logger = logger;
        }

        /// <summary>
        /// 生成日能耗报表（CSV 格式）。
        /// </summary>
        /// <param name="date">报表日期。</param>
        /// <param name="meterId">电表 ID（空表示全部电表）。</param>
        /// <param name="location">位置过滤（空表示全部位置，优先于 meterId）。</param>
        /// <returns>CSV 内容字符串。</returns>
        public async Task<string> GenerateDailyReportAsync(DateTime date, string? meterId = null, string? location = null)
        {
            _logger?.LogInformation("生成日报: Date={Date}, Meter={Meter}, Location={Location}",
                date.ToString("yyyy-MM-dd"), meterId ?? "all", location ?? "all");

            double total;
            int peakHour;
            double peakValue;
            Dictionary<string, double> breakdown;

            if (!string.IsNullOrEmpty(location))
            {
                // 按位置过滤 — 使用 QueryEnergy + 内存聚合
                var stats = await _statisticsService.GetDailyStatisticsAsync(date, location);
                // GetDailyStatisticsAsync 返回匿名对象，通过 dynamic 访问
                dynamic statsObj = stats;
                total = (double)statsObj.totalKwh;
                peakHour = (int)statsObj.peakHour;
                peakValue = (double)statsObj.peakValue;
                breakdown = await _statisticsService.GetLocationBreakdownAsync(date.Date, date.Date.AddDays(1));
            }
            else
            {
                // 按电表 ID 过滤 — 使用原有聚合查询
                total = await _statisticsService.GetDailyConsumptionAsync(meterId, date);
                var peak = await _statisticsService.GetPeakHourAsync(meterId, date);
                peakHour = peak.peakHour;
                peakValue = peak.peakValue;
                breakdown = await _statisticsService.GetLocationBreakdownAsync(date.Date, date.Date.AddDays(1));
            }

            var sb = new StringBuilder();
            sb.AppendLine("=== 蔚境智控 能耗日报 ===");
            sb.AppendLine($"日期,{date:yyyy-MM-dd}");
            sb.AppendLine($"电表,{meterId ?? "全部"}");
            sb.AppendLine($"总能耗,{total:F2} kWh");
            sb.AppendLine($"峰值时段,{peakHour:00}:00 - {peakHour + 1:00}:00");
            sb.AppendLine($"峰值能耗,{peakValue:F2} kWh");
            sb.AppendLine();
            sb.AppendLine("区域,能耗(kWh)");
            foreach (var kvp in breakdown.OrderByDescending(x => x.Value))
            {
                sb.AppendLine($"{kvp.Key},{kvp.Value:F2}");
            }

            return sb.ToString();
        }

        /// <summary>
        /// 生成月能耗报表（CSV 格式）。
        /// </summary>
        /// <param name="year">年份。</param>
        /// <param name="month">月份（1-12）。</param>
        /// <param name="meterId">电表 ID（空表示全部）。</param>
        /// <param name="location">位置过滤（空表示全部，优先于 meterId）。</param>
        /// <returns>CSV 内容字符串。</returns>
        public async Task<string> GenerateMonthlyReportAsync(int year, int month, string? meterId = null, string? location = null)
        {
            _logger?.LogInformation("生成月报: {Year}-{Month:D2}, Meter={Meter}, Location={Location}",
                year, month, meterId ?? "all", location ?? "all");

            double total;
            Dictionary<string, double> breakdown;
            List<(int day, double value)> dailyData;

            var daysInMonth = DateTime.DaysInMonth(year, month);
            var from = new DateTime(year, month, 1);
            var to = from.AddMonths(1);

            if (!string.IsNullOrEmpty(location))
            {
                // 按位置过滤 — 使用 location 过滤的月统计
                var stats = await _statisticsService.GetMonthlyStatisticsAsync(year, month, location);
                dynamic statsObj = stats;
                total = (double)statsObj.totalKwh;
                breakdown = await _statisticsService.GetLocationBreakdownAsync(from, to);

                // 逐日明细（按位置过滤）
                dailyData = new List<(int day, double value)>();
                for (int day = 1; day <= daysInMonth; day++)
                {
                    var dayStats = await _statisticsService.GetDailyStatisticsAsync(
                        new DateTime(year, month, day), location);
                    dynamic dayObj = dayStats;
                    dailyData.Add((day, (double)dayObj.totalKwh));
                }
            }
            else
            {
                // 按电表 ID 过滤
                total = await _statisticsService.GetMonthlyConsumptionAsync(meterId, year, month);
                breakdown = await _statisticsService.GetLocationBreakdownAsync(from, to);

                dailyData = new List<(int day, double value)>();
                for (int day = 1; day <= daysInMonth; day++)
                {
                    var date = new DateTime(year, month, day);
                    var dayTotal = await _statisticsService.GetDailyConsumptionAsync(meterId, date);
                    dailyData.Add((day, dayTotal));
                }
            }

            var sb = new StringBuilder();
            sb.AppendLine("=== 蔚境智控 能耗月报 ===");
            sb.AppendLine($"月份,{year}-{month:D2}");
            sb.AppendLine($"电表,{meterId ?? "全部"}");
            sb.AppendLine($"月总能耗,{total:F2} kWh");
            sb.AppendLine($"日均能耗,{(total / daysInMonth):F2} kWh");
            sb.AppendLine($"最高日能耗,{dailyData.Max(d => d.value):F2} kWh (第{dailyData.OrderByDescending(d => d.value).First().day}日)");
            sb.AppendLine();
            sb.AppendLine("日期,能耗(kWh)");
            foreach (var (day, value) in dailyData)
            {
                sb.AppendLine($"{year}-{month:D2}-{day:D2},{value:F2}");
            }
            sb.AppendLine();
            sb.AppendLine("区域,能耗(kWh)");
            foreach (var kvp in breakdown.OrderByDescending(x => x.Value))
            {
                sb.AppendLine($"{kvp.Key},{kvp.Value:F2}");
            }

            return sb.ToString();
        }

        /// <summary>
        /// 生成年能耗报表（CSV 格式）。
        /// </summary>
        /// <param name="year">年份。</param>
        /// <param name="meterId">电表 ID（空表示全部）。</param>
        /// <param name="location">位置过滤（空表示全部，优先于 meterId）。</param>
        /// <returns>CSV 内容字符串。</returns>
        public async Task<string> GenerateYearlyReportAsync(int year, string? meterId = null, string? location = null)
        {
            _logger?.LogInformation("生成年报: Year={Year}, Meter={Meter}, Location={Location}",
                year, meterId ?? "all", location ?? "all");

            double total;
            Dictionary<string, double> breakdown;
            List<(int month, double value)> monthlyData;

            var from = new DateTime(year, 1, 1);
            var to = from.AddYears(1);

            if (!string.IsNullOrEmpty(location))
            {
                // 按位置过滤
                var stats = await _statisticsService.GetYearlyStatisticsAsync(year, location);
                dynamic statsObj = stats;
                total = (double)statsObj.totalKwh;
                breakdown = await _statisticsService.GetLocationBreakdownAsync(from, to);

                // 逐月明细（按位置过滤）
                monthlyData = new List<(int month, double value)>();
                for (int m = 1; m <= 12; m++)
                {
                    var monthStats = await _statisticsService.GetMonthlyStatisticsAsync(year, m, location);
                    dynamic monthObj = monthStats;
                    monthlyData.Add((m, (double)monthObj.totalKwh));
                }
            }
            else
            {
                // 按电表 ID 过滤
                total = await _statisticsService.GetYearlyConsumptionAsync(meterId, year);
                breakdown = await _statisticsService.GetLocationBreakdownAsync(from, to);

                monthlyData = new List<(int month, double value)>();
                for (int m = 1; m <= 12; m++)
                {
                    var monthTotal = await _statisticsService.GetMonthlyConsumptionAsync(meterId, year, m);
                    monthlyData.Add((m, monthTotal));
                }
            }

            var sb = new StringBuilder();
            sb.AppendLine("=== 蔚境智控 能耗年报 ===");
            sb.AppendLine($"年份,{year}");
            sb.AppendLine($"电表,{meterId ?? "全部"}");
            sb.AppendLine($"年总能耗,{total:F2} kWh");
            sb.AppendLine($"月均能耗,{(total / 12):F2} kWh");
            sb.AppendLine($"最高月能耗,{monthlyData.Max(m => m.value):F2} kWh ({monthlyData.OrderByDescending(m => m.value).First().month}月)");
            sb.AppendLine();
            sb.AppendLine("月份,能耗(kWh)");
            foreach (var (month, value) in monthlyData)
            {
                sb.AppendLine($"{year}-{month:D2},{value:F2}");
            }
            sb.AppendLine();
            sb.AppendLine("区域,能耗(kWh)");
            foreach (var kvp in breakdown.OrderByDescending(x => x.Value))
            {
                sb.AppendLine($"{kvp.Key},{kvp.Value:F2}");
            }

            return sb.ToString();
        }

        /// <summary>
        /// 将报表内容保存到文件。
        /// </summary>
        /// <param name="content">报表内容。</param>
        /// <param name="filePath">文件路径。</param>
        /// <returns>保存任务。</returns>
        public async Task SaveToFileAsync(string content, string filePath)
        {
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            await File.WriteAllTextAsync(filePath, content, Encoding.UTF8);
            _logger?.LogInformation("报表已保存: {Path}", filePath);
        }
    }
}
