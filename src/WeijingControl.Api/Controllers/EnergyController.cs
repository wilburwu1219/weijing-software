using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using WeijingControl.Api.Models;
using WeijingControl.Core.Energy;

namespace WeijingControl.Api.Controllers
{
    /// <summary>
    /// 能耗统计 API — 提供日/月/年统计、峰值时段分析、分区对比和 CSV 导出。
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class EnergyController : ControllerBase
    {
        private readonly EnergyStatisticsService _statsService;
        private readonly EnergyReportGenerator _reportGenerator;
        private readonly ILogger<EnergyController> _logger;

        public EnergyController(
            EnergyStatisticsService statsService,
            EnergyReportGenerator reportGenerator,
            ILogger<EnergyController> logger)
        {
            _statsService = statsService;
            _reportGenerator = reportGenerator;
            _logger = logger;
        }

        /// <summary>日统计</summary>
        [HttpGet("daily")]
        public async Task<ApiResponse<object>> Daily(
            [FromQuery] string? date = null,
            [FromQuery] string? location = null)
        {
            var queryDate = string.IsNullOrEmpty(date) ? DateTime.Today : DateTime.Parse(date);
            var data = await _statsService.GetDailyStatisticsAsync(queryDate, location ?? string.Empty);
            return ApiResponse<object>.Success(data);
        }

        /// <summary>月统计</summary>
        [HttpGet("monthly")]
        public async Task<ApiResponse<object>> Monthly(
            [FromQuery] int? year = null,
            [FromQuery] int? month = null,
            [FromQuery] string? location = null)
        {
            var queryYear = year ?? DateTime.Now.Year;
            var queryMonth = month ?? DateTime.Now.Month;
            var data = await _statsService.GetMonthlyStatisticsAsync(queryYear, queryMonth, location ?? string.Empty);
            return ApiResponse<object>.Success(data);
        }

        /// <summary>年统计</summary>
        [HttpGet("yearly")]
        public async Task<ApiResponse<object>> Yearly(
            [FromQuery] int? year = null,
            [FromQuery] string? location = null)
        {
            var queryYear = year ?? DateTime.Now.Year;
            var data = await _statsService.GetYearlyStatisticsAsync(queryYear, location ?? string.Empty);
            return ApiResponse<object>.Success(data);
        }

        /// <summary>峰值时段分析</summary>
        [HttpGet("peakHours")]
        public async Task<ApiResponse<object>> PeakHours(
            [FromQuery] string? date = null,
            [FromQuery] string? location = null)
        {
            var queryDate = string.IsNullOrEmpty(date) ? DateTime.Today : DateTime.Parse(date);
            var data = await _statsService.GetPeakHoursAsync(queryDate, location ?? string.Empty);
            return ApiResponse<object>.Success(data);
        }

        /// <summary>分区域能耗对比</summary>
        [HttpGet("byLocation")]
        public async Task<ApiResponse<object>> ByLocation(
            [FromQuery] string? date = null)
        {
            var queryDate = string.IsNullOrEmpty(date) ? DateTime.Today : DateTime.Parse(date);
            var data = await _statsService.GetByLocationAsync(queryDate);
            return ApiResponse<object>.Success(data);
        }

        /// <summary>导出 CSV 报表</summary>
        [HttpGet("export")]
        public async Task<IActionResult> Export(
            [FromQuery] string type = "daily",
            [FromQuery] string? date = null,
            [FromQuery] int? year = null,
            [FromQuery] int? month = null,
            [FromQuery] string? location = null)
        {
            try
            {
                string csv;
                string fileName;

                switch (type.ToLowerInvariant())
                {
                    case "daily":
                        var dailyDate = string.IsNullOrEmpty(date) ? DateTime.Today : DateTime.Parse(date);
                        csv = await _reportGenerator.GenerateDailyReportAsync(dailyDate, location: location);
                        fileName = $"energy_daily_{dailyDate:yyyyMMdd}.csv";
                        break;

                    case "monthly":
                        var mYear = year ?? DateTime.Now.Year;
                        var mMonth = month ?? DateTime.Now.Month;
                        csv = await _reportGenerator.GenerateMonthlyReportAsync(mYear, mMonth, location: location);
                        fileName = $"energy_monthly_{mYear}{mMonth:D2}.csv";
                        break;

                    case "yearly":
                        var yYear = year ?? DateTime.Now.Year;
                        csv = await _reportGenerator.GenerateYearlyReportAsync(yYear, location: location);
                        fileName = $"energy_yearly_{yYear}.csv";
                        break;

                    default:
                        return BadRequest(ApiResponse<object>.Error(400, "不支持的报表类型，可选: daily, monthly, yearly"));
                }

                var bytes = System.Text.Encoding.UTF8.GetPreamble()
                    .Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray();

                return File(bytes, "text/csv", fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "能耗报表导出异常: Type={Type}", type);
                return BadRequest(ApiResponse<object>.Error(500, $"导出失败: {ex.Message}"));
            }
        }
    }
}
