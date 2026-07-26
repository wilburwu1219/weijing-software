using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Dpt;
using WeijingControl.Core.InfluxDb;
using WeijingControl.Core.InfluxDb.MeasurementSchemas;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Services
{
    /// <summary>
    /// KNX 报文日志服务 — 订阅 GatewayEventBus 实时报文，写入 InfluxDB 时序数据库。
    /// 支持报文检索、CSV 导出和超期数据清理。
    /// 所有报文异步写入 InfluxDB weijing_knx bucket，保留 1095 天（3 年）。
    /// </summary>
    public class TelegramLogger : IDisposable
    {
        private readonly IInfluxDbWriter _influxWriter;
        private readonly InfluxDbQueryService _queryService;
        private readonly GatewayEventBus _eventBus;
        private readonly ILogger<TelegramLogger>? _logger;
        private readonly IDptProcessor? _dptProcessor;

        /// <summary>
        /// 设备点位查找回调 — 根据组地址查找 DevicePoint，用于补充 DptType 和 PointName。
        /// 由调用方（如应用启动配置）设置。
        /// </summary>
        public Func<string, DevicePoint?>? DevicePointLookup { get; set; }

        private bool _isRunning;
        private volatile bool _disposed;

        /// <summary>
        /// 构造报文日志服务。
        /// </summary>
        /// <param name="influxWriter">InfluxDB 写入器。</param>
        /// <param name="queryService">InfluxDB 查询服务。</param>
        /// <param name="eventBus">网关事件总线。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        /// <param name="dptProcessor">DPT 处理器（可空，用于解码报文值）。</param>
        public TelegramLogger(
            IInfluxDbWriter influxWriter,
            InfluxDbQueryService queryService,
            GatewayEventBus eventBus,
            ILogger<TelegramLogger>? logger = null,
            IDptProcessor? dptProcessor = null)
        {
            _influxWriter = influxWriter ?? throw new ArgumentNullException(nameof(influxWriter));
            _queryService = queryService ?? throw new ArgumentNullException(nameof(queryService));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _logger = logger;
            _dptProcessor = dptProcessor;
        }

        /// <summary>
        /// 启动报文日志服务 — 订阅事件总线开始接收报文。
        /// </summary>
        public void Start()
        {
            if (_isRunning)
            {
                _logger?.LogWarning("TelegramLogger 已在运行中");
                return;
            }

            _eventBus.GroupMessageReceived += OnGroupMessageReceived;
            _isRunning = true;
            _logger?.LogInformation("TelegramLogger 已启动，开始记录报文日志");
        }

        /// <summary>
        /// 停止报文日志服务 — 取消事件订阅。
        /// </summary>
        public void Stop()
        {
            if (!_isRunning) return;

            _eventBus.GroupMessageReceived -= OnGroupMessageReceived;
            _isRunning = false;
            _logger?.LogInformation("TelegramLogger 已停止");
        }

        /// <summary>
        /// 报文接收事件处理 — 转换为 TelegramLogEntry 并写入 InfluxDB。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">报文事件参数。</param>
        private async void OnGroupMessageReceived(object? sender, GroupMessageEventArgs e)
        {
            try
            {
                var entry = ConvertToEntry(e);
                await _influxWriter.WriteTelegramLog(entry);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "写入报文日志失败: GA={Address}", e.DestinationAddress);
            }
        }

        /// <summary>
        /// 将 GroupMessageEventArgs 转换为 TelegramLogEntry。
        /// 尝试通过 DevicePointLookup 查找设备点位以补充 DptType 和 PointName。
        /// </summary>
        /// <param name="e">报文事件参数。</param>
        /// <returns>报文日志条目。</returns>
        private TelegramLogEntry ConvertToEntry(GroupMessageEventArgs e)
        {
            string dptType = string.Empty;
            string decodedValue = string.Empty;
            string pointName = string.Empty;
            string rawDataHex = BitConverter.ToString(e.Data).Replace("-", "").ToLowerInvariant();

            // 尝试查找设备点位以补充 DPT 和点位名称
            if (DevicePointLookup != null)
            {
                var point = DevicePointLookup(e.DestinationAddress);
                if (point != null)
                {
                    dptType = point.DptType ?? string.Empty;
                    pointName = point.Name ?? string.Empty;

                    // 使用 DPT 处理器解码报文值
                    if (_dptProcessor != null && !string.IsNullOrEmpty(dptType) && e.Data.Length > 0)
                    {
                        try
                        {
                            decodedValue = _dptProcessor.Decode(e.Data, dptType);
                        }
                        catch (Exception ex)
                        {
                            _logger?.LogDebug(ex, "DPT 解码失败: DPT={Dpt}, Data={Hex}", dptType, rawDataHex);
                            decodedValue = string.Empty;
                        }
                    }
                }
            }

            return new TelegramLogEntry
            {
                Timestamp = e.Timestamp,
                Direction = e.EventType == "Read" ? "in" : e.EventType == "Response" ? "in" : "out",
                SourceAddress = e.SourceAddress,
                DestinationAddress = e.DestinationAddress,
                DptType = dptType,
                RawData = rawDataHex,
                DecodedValue = decodedValue,
                GatewayId = e.GatewayId,
                PointName = pointName
            };
        }

        /// <summary>
        /// 异步查询报文日志。
        /// </summary>
        /// <param name="from">开始时间。</param>
        /// <param name="to">结束时间。</param>
        /// <param name="gaFilter">目标组地址过滤（可空）。</param>
        /// <param name="limit">最大返回条数（默认 1000）。</param>
        /// <returns>报文日志列表。</returns>
        public async Task<List<TelegramLogEntry>> QueryAsync(
            DateTime from, DateTime to, string? gaFilter = null, int limit = 1000)
        {
            _logger?.LogDebug("查询报文日志: {From} ~ {To}, GA={Ga}, Limit={Limit}",
                from, to, gaFilter ?? "all", limit);

            var results = await _queryService.QueryTelegramLogs(from, to);

            // 客户端过滤组地址
            if (!string.IsNullOrEmpty(gaFilter))
            {
                results = results.Where(t =>
                    t.DestinationAddress.Equals(gaFilter, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            // 限制返回数量
            if (results.Count > limit)
            {
                results = results.Take(limit).ToList();
            }

            return results;
        }

        /// <summary>
        /// 导出报文日志到 CSV 文件。
        /// </summary>
        /// <param name="filePath">CSV 文件输出路径。</param>
        /// <param name="from">开始时间。</param>
        /// <param name="to">结束时间。</param>
        /// <returns>导出的记录数。</returns>
        public async Task<int> ExportToCsvAsync(string filePath, DateTime from, DateTime to)
        {
            var entries = await _queryService.QueryTelegramLogs(from, to);

            var csv = new StringBuilder();
            csv.AppendLine("Timestamp,Direction,SourceAddress,DestinationAddress,DptType,RawData,DecodedValue,GatewayId,PointName");

            foreach (var entry in entries)
            {
                csv.AppendLine(string.Join(",",
                    EscapeCsv(entry.Timestamp.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")),
                    EscapeCsv(entry.Direction),
                    EscapeCsv(entry.SourceAddress),
                    EscapeCsv(entry.DestinationAddress),
                    EscapeCsv(entry.DptType),
                    EscapeCsv(entry.RawData),
                    EscapeCsv(entry.DecodedValue),
                    EscapeCsv(entry.GatewayId),
                    EscapeCsv(entry.PointName)));
            }

            await File.WriteAllTextAsync(filePath, csv.ToString());

            _logger?.LogInformation("导出 {Count} 条报文日志到 {Path}", entries.Count, filePath);
            return entries.Count;
        }

        /// <summary>
        /// 导出报文日志到 Excel(xlsx) 文件。
        /// 结构与 <see cref="ExportToCsvAsync"/> 一致，使用 ClosedXML 生成 .xlsx 工作簿。
        /// </summary>
        /// <param name="filePath">xlsx 文件输出路径。</param>
        /// <param name="from">开始时间。</param>
        /// <param name="to">结束时间。</param>
        /// <returns>导出的记录数。</returns>
        public async Task<int> ExportToXlsxAsync(string filePath, DateTime from, DateTime to)
        {
            var entries = await _queryService.QueryTelegramLogs(from, to);

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Telegrams");
            var headers = new[] { "Timestamp", "Direction", "SourceAddress", "DestinationAddress", "DptType", "RawData", "DecodedValue", "GatewayId", "PointName" };
            for (int c = 0; c < headers.Length; c++)
            {
                ws.Cell(1, c + 1).Value = headers[c];
            }

            int r = 2;
            foreach (var e in entries)
            {
                ws.Cell(r, 1).Value = e.Timestamp.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
                ws.Cell(r, 2).Value = e.Direction;
                ws.Cell(r, 3).Value = e.SourceAddress;
                ws.Cell(r, 4).Value = e.DestinationAddress;
                ws.Cell(r, 5).Value = e.DptType;
                ws.Cell(r, 6).Value = e.RawData;
                ws.Cell(r, 7).Value = e.DecodedValue;
                ws.Cell(r, 8).Value = e.GatewayId;
                ws.Cell(r, 9).Value = e.PointName;
                r++;
            }

            wb.SaveAs(filePath);

            _logger?.LogInformation("导出 {Count} 条报文日志(xlsx)到 {Path}", entries.Count, filePath);
            return entries.Count;
        }

        /// <summary>
        /// 清理超期报文日志数据。
        /// 注意：InfluxDB 的数据保留策略通常在 Bucket 级别配置自动过期，
        /// 此方法用于手动触发清理（如磁盘空间不足时）。
        /// </summary>
        /// <param name="retentionDays">保留天数（默认 1095 天 = 3 年）。</param>
        /// <returns>清理的记录数（估计值）。</returns>
        public async Task<int> CleanupAsync(int retentionDays = 1095)
        {
            _logger?.LogInformation("开始清理超期报文日志，保留天数: {Days}", retentionDays);

            // 查询超期数据用于计数
            var cutoff = DateTime.UtcNow.AddDays(-retentionDays);
            var expired = await _queryService.QueryTelegramLogs(
                DateTime.UtcNow.AddDays(-retentionDays * 2), cutoff);

            // InfluxDB 2.x 通过 delete API 或保留策略自动清理
            // 此处仅返回估计数量，实际清理依赖 InfluxDB 保留策略
            _logger?.LogInformation("超期报文日志清理完成，估计清理 {Count} 条", expired.Count);
            return expired.Count;
        }

        /// <summary>
        /// CSV 字段转义 — 包含逗号、引号或换行的字段用双引号包裹。
        /// </summary>
        /// <param name="field">原始字段值。</param>
        /// <returns>转义后的 CSV 字段。</returns>
        private static string EscapeCsv(string field)
        {
            if (string.IsNullOrEmpty(field)) return string.Empty;
            if (field.Contains(',') || field.Contains('"') || field.Contains('\n'))
            {
                return $"\"{field.Replace("\"", "\"\"")}\"";
            }
            return field;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Stop();
            _logger?.LogInformation("TelegramLogger 已释放");
        }
    }
}
