using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.InfluxDb.MeasurementSchemas;
using WeijingControl.Core.Models;
using WeijingControl.Core.Storage;

namespace WeijingControl.Core.InfluxDb
{
    /// <summary>
    /// InfluxDB Flux 查询服务 — 提供报文日志、能耗和设备状态的高级查询方法。
    /// 内部构建 Flux 查询字符串，委托 IInfluxDbWriter 执行。
    /// </summary>
    public class InfluxDbQueryService
    {
        private readonly IInfluxDbWriter _influxWriter;
        private readonly ConfigService _configService;
        private readonly ILogger<InfluxDbQueryService> _logger;

        /// <summary>
        /// 构造函数。
        /// </summary>
        /// <param name="influxWriter">InfluxDB 写入器（含查询功能）。</param>
        /// <param name="configService">配置服务。</param>
        /// <param name="logger">日志记录器。</param>
        public InfluxDbQueryService(
            IInfluxDbWriter influxWriter,
            ConfigService configService,
            ILogger<InfluxDbQueryService> logger)
        {
            _influxWriter = influxWriter;
            _configService = configService;
            _logger = logger;
        }

        /// <summary>
        /// 查询 KNX 报文日志。
        /// </summary>
        /// <param name="start">开始时间</param>
        /// <param name="end">结束时间</param>
        /// <param name="gatewayId">网关 ID（空表示全部）</param>
        /// <returns>报文日志条目列表</returns>
        public async Task<List<TelegramLogEntry>> QueryTelegramLogs(
            DateTime start, DateTime end, string gatewayId = "")
        {
            var config = _configService.GetInfluxDbConfig();
            var flux = BuildFluxQuery(
                config.BucketKnx,
                TelegramLogMeasurement.Name,
                start, end,
                string.IsNullOrEmpty(gatewayId) ? null : $"{TelegramLogMeasurement.TagGatewayId}=\"{gatewayId}\"");

            _logger.LogDebug("查询报文日志 Flux: {Flux}", flux);
            return await _influxWriter.Query<TelegramLogEntry>(flux);
        }

        /// <summary>
        /// 查询能耗数据。
        /// </summary>
        /// <param name="start">开始时间</param>
        /// <param name="end">结束时间</param>
        /// <param name="location">位置（空表示全部）</param>
        /// <returns>能耗记录列表</returns>
        public async Task<List<EnergyRecord>> QueryEnergy(
            DateTime start, DateTime end, string location = "")
        {
            var config = _configService.GetInfluxDbConfig();
            var flux = BuildFluxQuery(
                config.BucketEnergy,
                EnergyConsumptionMeasurement.Name,
                start, end,
                string.IsNullOrEmpty(location) ? null : $"{EnergyConsumptionMeasurement.TagLocation}=\"{location}\"");

            _logger.LogDebug("查询能耗 Flux: {Flux}", flux);
            return await _influxWriter.Query<EnergyRecord>(flux);
        }

        /// <summary>
        /// 查询设备状态历史。
        /// </summary>
        /// <param name="pointId">设备点位 ID</param>
        /// <param name="start">开始时间</param>
        /// <param name="end">结束时间</param>
        /// <returns>设备点位状态列表</returns>
        public async Task<List<DevicePoint>> QueryDeviceStatus(
            string pointId, DateTime start, DateTime end)
        {
            var config = _configService.GetInfluxDbConfig();
            var flux = BuildFluxQuery(
                config.BucketStatus,
                DeviceStatusMeasurement.Name,
                start, end,
                $"{DeviceStatusMeasurement.TagPointId}=\"{pointId}\"");

            _logger.LogDebug("查询设备状态 Flux: {Flux}", flux);
            return await _influxWriter.Query<DevicePoint>(flux);
        }

        /// <summary>
        /// 查询 KNX 报文日志（带组地址过滤和数量限制）。
        /// 支持 destination_address 标签过滤。
        /// </summary>
        /// <param name="from">开始时间。</param>
        /// <param name="to">结束时间。</param>
        /// <param name="gaFilter">目标组地址过滤（可空，空表示不过滤）。</param>
        /// <param name="limit">最大返回条数（默认 1000）。</param>
        /// <returns>报文日志条目列表。</returns>
        public async Task<List<TelegramLogEntry>> QueryTelegramLogsWithFilter(
            DateTime from, DateTime to, string? gaFilter = null, int limit = 1000)
        {
            var config = _configService.GetInfluxDbConfig();
            var startStr = from.ToString("yyyy-MM-ddTHH:mm:ssZ");
            var endStr = to.ToString("yyyy-MM-ddTHH:mm:ssZ");

            var flux = $"from(bucket: \"{config.BucketKnx}\")\n" +
                       $"  |> range(start: {startStr}, stop: {endStr})\n" +
                       $"  |> filter(fn: (r) => r._measurement == \"{TelegramLogMeasurement.Name}\")";

            if (!string.IsNullOrEmpty(gaFilter))
            {
                flux += $"\n  |> filter(fn: (r) => r.{TelegramLogMeasurement.TagDestAddr} == \"{gaFilter}\")";
            }

            flux += $"\n  |> sort(columns: [\"_time\"], desc: true)\n" +
                    $"  |> limit(n: {limit})";

            _logger.LogDebug("查询报文日志（带过滤）Flux: {Flux}", flux);
            return await _influxWriter.Query<TelegramLogEntry>(flux);
        }

        /// <summary>
        /// 查询能耗数据（带聚合统计）。
        /// 支持按时间窗口聚合（日/月/年）和按电表 ID 过滤。
        /// </summary>
        /// <param name="from">开始时间。</param>
        /// <param name="to">结束时间。</param>
        /// <param name="meterId">电表 ID 过滤（可空）。</param>
        /// <param name="aggregateWindow">聚合窗口（如 "1h", "1d", "1mo"）。</param>
        /// <returns>聚合后的能耗记录列表。</returns>
        public async Task<List<EnergyRecord>> QueryEnergyAggregated(
            DateTime from, DateTime to, string? meterId = null, string aggregateWindow = "1d")
        {
            var config = _configService.GetInfluxDbConfig();
            var startStr = from.ToString("yyyy-MM-ddTHH:mm:ssZ");
            var endStr = to.ToString("yyyy-MM-ddTHH:mm:ssZ");

            var flux = $"from(bucket: \"{config.BucketEnergy}\")\n" +
                       $"  |> range(start: {startStr}, stop: {endStr})\n" +
                       $"  |> filter(fn: (r) => r._measurement == \"{EnergyConsumptionMeasurement.Name}\")";

            if (!string.IsNullOrEmpty(meterId))
            {
                flux += $"\n  |> filter(fn: (r) => r.{EnergyConsumptionMeasurement.TagMeterId} == \"{meterId}\")";
            }

            flux += $"\n  |> aggregateWindow(every: {aggregateWindow}, fn: sum, createEmpty: false)\n" +
                    $"  |> sort(columns: [\"_time\"])";

            _logger.LogDebug("查询能耗（聚合）Flux: {Flux}", flux);
            return await _influxWriter.Query<EnergyRecord>(flux);
        }

        /// <summary>
        /// 构建 Flux 查询字符串。
        /// </summary>
        /// <param name="bucket">Bucket 名称</param>
        /// <param name="measurement">Measurement 名称</param>
        /// <param name="start">开始时间</param>
        /// <param name="end">结束时间</param>
        /// <param name="tagFilter">Tag 过滤条件（可空）</param>
        /// <returns>Flux 查询字符串</returns>
        private string BuildFluxQuery(
            string bucket, string measurement,
            DateTime start, DateTime end,
            string? tagFilter)
        {
            var startStr = start.ToString("yyyy-MM-ddTHH:mm:ssZ");
            var endStr = end.ToString("yyyy-MM-ddTHH:mm:ssZ");

            var flux = $"from(bucket: \"{bucket}\")\n" +
                       $"  |> range(start: {startStr}, stop: {endStr})\n" +
                       $"  |> filter(fn: (r) => r._measurement == \"{measurement}\")";

            if (!string.IsNullOrEmpty(tagFilter))
            {
                flux += $"\n  |> filter(fn: (r) => r.{tagFilter})";
            }

            flux += "\n  |> sort(columns: [\"_time\"])";

            return flux;
        }
    }
}
