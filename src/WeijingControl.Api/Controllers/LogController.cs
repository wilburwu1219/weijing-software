using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WeijingControl.Api.Models;
using WeijingControl.Api.Models.Dto;
using WeijingControl.Core.Services;

namespace WeijingControl.Api.Controllers
{
    /// <summary>
    /// 日志查询 API — KNX 报文日志和审计日志查询，支持分页和 CSV 导出。
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class LogController : ControllerBase
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly TelegramLogger _telegramLogger;
        private readonly ILogger<LogController> _logger;

        public LogController(
            IServiceProvider serviceProvider,
            TelegramLogger telegramLogger,
            ILogger<LogController> logger)
        {
            _serviceProvider = serviceProvider;
            _telegramLogger = telegramLogger;
            _logger = logger;
        }

        /// <summary>查询 KNX 报文日志</summary>
        [HttpGet("telegrams")]
        public async Task<ApiResponse<PagedResult<object>>> Telegrams(
            [FromQuery] DateTime? startTime = null,
            [FromQuery] DateTime? endTime = null,
            [FromQuery] string? gatewayId = null,
            [FromQuery] string? pointName = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            var from = startTime ?? DateTime.UtcNow.AddDays(-1);
            var to = endTime ?? DateTime.UtcNow;

            var telegrams = await _telegramLogger.QueryAsync(from, to, null, page * pageSize);

            // 客户端过滤
            var filtered = telegrams.AsEnumerable();

            if (!string.IsNullOrEmpty(gatewayId))
                filtered = filtered.Where(t => t.GatewayId.Equals(gatewayId, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrEmpty(pointName))
                filtered = filtered.Where(t => t.PointName.Contains(pointName, StringComparison.OrdinalIgnoreCase));

            var paged = filtered
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(t => (object)new
                {
                    timestamp = t.Timestamp,
                    direction = t.Direction,
                    sourceAddress = t.SourceAddress,
                    destinationAddress = t.DestinationAddress,
                    dptType = t.DptType,
                    rawData = t.RawData,
                    decodedValue = t.DecodedValue,
                    gatewayId = t.GatewayId,
                    pointName = t.PointName
                })
                .ToList();

            var result = new PagedResult<object>
            {
                Items = paged,
                Total = filtered.Count(),
                Page = page,
                PageSize = pageSize
            };

            return ApiResponse<PagedResult<object>>.Success(result);
        }

        /// <summary>查询审计日志</summary>
        [HttpGet("audits")]
        [Authorize]
        public async Task<ApiResponse<PagedResult<object>>> Audits(
            [FromQuery] string? userId = null,
            [FromQuery] string? action = null,
            [FromQuery] DateTime? startTime = null,
            [FromQuery] DateTime? endTime = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            using var scope = _serviceProvider.CreateScope();
            var auditService = scope.ServiceProvider.GetRequiredService<AuditService>();

            var audits = await auditService.GetRecentAsync(page * pageSize);

            // 客户端过滤
            var filtered = audits.AsEnumerable();

            if (!string.IsNullOrEmpty(userId))
                filtered = filtered.Where(a => a.UserId.Equals(userId, StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrEmpty(action))
                filtered = filtered.Where(a => a.Action.Contains(action, StringComparison.OrdinalIgnoreCase));

            var paged = filtered
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(a => (object)new
                {
                    id = a.Id,
                    userId = a.UserId,
                    action = a.Action,
                    target = a.Target,
                    detail = a.Detail,
                    ipAddress = a.IpAddress,
                    createdAt = a.CreatedAt
                })
                .ToList();

            var result = new PagedResult<object>
            {
                Items = paged,
                Total = filtered.Count(),
                Page = page,
                PageSize = pageSize
            };

            return ApiResponse<PagedResult<object>>.Success(result);
        }

        /// <summary>导出报文日志 CSV</summary>
        [HttpGet("exportTelegrams")]
        public async Task<IActionResult> ExportTelegrams(
            [FromQuery] DateTime? startTime = null,
            [FromQuery] DateTime? endTime = null)
        {
            var from = startTime ?? DateTime.UtcNow.AddDays(-7);
            var to = endTime ?? DateTime.UtcNow;

            var tempPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"telegrams_{DateTime.UtcNow:yyyyMMddHHmmss}.csv");
            var count = await _telegramLogger.ExportToCsvAsync(tempPath, from, to);

            var bytes = await System.IO.File.ReadAllBytesAsync(tempPath);

            // 清理临时文件
            try { System.IO.File.Delete(tempPath); } catch { }

            return File(bytes, "text/csv", $"telegrams_{from:yyyyMMdd}_{to:yyyyMMdd}.csv");
        }

        /// <summary>导出报文日志 Excel(xlsx)</summary>
        [HttpGet("exportTelegramsExcel")]
        public async Task<IActionResult> ExportTelegramsExcel(
            [FromQuery] DateTime? startTime = null,
            [FromQuery] DateTime? endTime = null)
        {
            var from = startTime ?? DateTime.UtcNow.AddDays(-7);
            var to = endTime ?? DateTime.UtcNow;
            var tempPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"telegrams_{DateTime.UtcNow:yyyyMMddHHmmss}.xlsx");
            var count = await _telegramLogger.ExportToXlsxAsync(tempPath, from, to);
            var bytes = await System.IO.File.ReadAllBytesAsync(tempPath);
            try { System.IO.File.Delete(tempPath); } catch { }
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"telegrams_{from:yyyyMMdd}_{to:yyyyMMdd}.xlsx");
        }
    }
}
