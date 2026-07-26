using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using InfluxDB.Client;
using InfluxDB.Client.Api.Domain;
using InfluxDB.Client.Core.Flux.Domain;
using InfluxDB.Client.Writes;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.InfluxDb.MeasurementSchemas;
using WeijingControl.Core.Models;
using WeijingControl.Core.Storage;

namespace WeijingControl.Core.InfluxDb
{
    /// <summary>
    /// InfluxDB 批量写入实现 — 使用 Channel&lt;T&gt; 实现异步批量写入。
    /// 写入失败时降级到 ConfigPaths.InfluxFallbackPath 本地文件。
    /// </summary>
    public class InfluxDbWriter : IInfluxDbWriter, IDisposable
    {
        private readonly ConfigService _configService;
        private readonly ILogger<InfluxDbWriter> _logger;

        private InfluxDBClient? _client;
        private WriteApiAsync? _writeApi;
        private QueryApi? _queryApi;

        private readonly Channel<WriteItem> _writeChannel;
        private readonly Task _consumerTask;
        private readonly CancellationTokenSource _cts;
        private int _initialized = 0; // 0=not initialized, 1=initialized
        private bool _disposed = false;

        /// <summary>
        /// 构造函数。
        /// </summary>
        /// <param name="configService">配置服务。</param>
        /// <param name="logger">日志记录器。</param>
        public InfluxDbWriter(ConfigService configService, ILogger<InfluxDbWriter> logger)
        {
            _configService = configService;
            _logger = logger;

            _writeChannel = Channel.CreateUnbounded<WriteItem>(new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false
            });

            _cts = new CancellationTokenSource();
            _consumerTask = Task.Run(() => ConsumeWriteChannelAsync(_cts.Token));
        }

        /// <summary>
        /// 写入条目（内部结构体）。
        /// </summary>
        private readonly struct WriteItem
        {
            public PointData Point { get; }
            public string Bucket { get; }

            public WriteItem(PointData point, string bucket)
            {
                Point = point;
                Bucket = bucket;
            }
        }

        /// <summary>
        /// 懒初始化 InfluxDB 客户端，确保 Bucket 存在。
        /// 线程安全，只执行一次。
        /// </summary>
        private async Task InitializeAsync()
        {
            if (Interlocked.CompareExchange(ref _initialized, 1, 0) != 0)
                return;

            var config = _configService.GetInfluxDbConfig();

            if (string.IsNullOrWhiteSpace(config.Url) || string.IsNullOrWhiteSpace(config.Token))
            {
                _logger.LogWarning("InfluxDB 未配置 (Url 或 Token 为空)，写入将降级到本地文件: {Path}",
                    ConfigPaths.InfluxFallbackPath);
                return;
            }

            try
            {
                _client = new InfluxDBClient(config.Url, config.Token.Trim());
                _writeApi = _client.GetWriteApiAsync();
                _queryApi = _client.GetQueryApi();

                // 确保 Bucket 存在
                await EnsureBucketExistsAsync(config.BucketKnx, config.RetentionDays);
                await EnsureBucketExistsAsync(config.BucketEnergy, config.RetentionDays);
                await EnsureBucketExistsAsync(config.BucketStatus, 90);

                _logger.LogInformation("InfluxDB 客户端初始化成功: {Url}", config.Url);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "InfluxDB 客户端初始化失败，写入将降级到本地文件");
                _client?.Dispose();
                _client = null;
                _writeApi = null;
                _queryApi = null;
            }
        }

        /// <summary>
        /// 确保指定 Bucket 存在，不存在则创建。
        /// </summary>
        private async Task EnsureBucketExistsAsync(string bucketName, int retentionDays)
        {
            if (_client == null || string.IsNullOrWhiteSpace(bucketName))
                return;

            try
            {
                var bucketsApi = _client.GetBucketsApi();
                var existing = await bucketsApi.FindBucketByNameAsync(bucketName);
                if (existing != null)
                    return;

                // 查找组织 ID
                var orgsApi = _client.GetOrganizationsApi();
                var orgs = await orgsApi.FindOrganizationsAsync();
                var org = orgs.FirstOrDefault();
                if (org == null)
                {
                    _logger.LogWarning("InfluxDB 组织不存在，无法创建 Bucket: {Bucket}", bucketName);
                    return;
                }

                var retention = new BucketRetentionRules(BucketRetentionRules.TypeEnum.Expire,
                    (long)retentionDays * 24 * 3600);
                await bucketsApi.CreateBucketAsync(bucketName, retention, org.Id);
                _logger.LogInformation("InfluxDB Bucket 已创建: {Bucket} (保留 {Days} 天)", bucketName, retentionDays);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "确保 Bucket 存在时出错: {Bucket}", bucketName);
            }
        }

        /// <inheritdoc/>
        public async Task WriteTelegramLog(TelegramLogEntry entry)
        {
            await InitializeAsync();
            var point = BuildPoint_TelegramLog(entry);
            var config = _configService.GetInfluxDbConfig();
            await _writeChannel.Writer.WriteAsync(new WriteItem(point, config.BucketKnx));
        }

        /// <inheritdoc/>
        public async Task WriteEnergy(EnergyRecord record)
        {
            await InitializeAsync();
            var point = BuildPoint_Energy(record);
            var config = _configService.GetInfluxDbConfig();
            await _writeChannel.Writer.WriteAsync(new WriteItem(point, config.BucketEnergy));
        }

        /// <inheritdoc/>
        public async Task WriteDeviceStatus(DevicePoint point, string status)
        {
            await InitializeAsync();
            var pointData = BuildPoint_Status(point, status);
            var config = _configService.GetInfluxDbConfig();
            await _writeChannel.Writer.WriteAsync(new WriteItem(pointData, config.BucketStatus));
        }

        /// <inheritdoc/>
        public async Task Flush()
        {
            // 等待 channel 排空
            while (_writeChannel.Reader.TryRead(out _))
            {
                // 让消费者处理
                await Task.Delay(10);
            }
        }

        /// <inheritdoc/>
        public async Task<List<T>> Query<T>(string flux) where T : class, new()
        {
            await InitializeAsync();

            if (_queryApi == null)
            {
                _logger.LogWarning("InfluxDB 查询不可用（客户端未初始化）");
                return new List<T>();
            }

            var config = _configService.GetInfluxDbConfig();

            try
            {
                var tables = await _queryApi.QueryAsync(flux, config.Org);
                return MapFluxResults<T>(tables);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "InfluxDB 查询失败: {Flux}", flux);
                return new List<T>();
            }
        }

        /// <summary>
        /// 后台消费任务 — 从 Channel 读取数据，批量写入 InfluxDB。
        /// </summary>
        private async Task ConsumeWriteChannelAsync(CancellationToken ct)
        {
            var config = _configService.GetInfluxDbConfig();
            var batchSize = config.BatchSize > 0 ? config.BatchSize : 1000;
            var flushInterval = TimeSpan.FromSeconds(config.FlushIntervalSec > 0 ? config.FlushIntervalSec : 1);
            var batch = new List<WriteItem>(batchSize);

            using var timer = new PeriodicTimer(flushInterval);

            try
            {
                while (!ct.IsCancellationRequested)
                {
                    // 尝试读取数据填满批次
                    while (_writeChannel.Reader.TryRead(out var item))
                    {
                        batch.Add(item);
                        if (batch.Count >= batchSize)
                        {
                            await WriteBatchWithFallbackAsync(batch);
                            batch.Clear();
                        }
                    }

                    // 等待下一次定时刷新
                    try
                    {
                        await timer.WaitForNextTickAsync(ct);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }

                    // 定时刷新待写入数据
                    if (batch.Count > 0)
                    {
                        await WriteBatchWithFallbackAsync(batch);
                        batch.Clear();
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "InfluxDB 写入消费者异常退出");
            }
            finally
            {
                // 退出前刷新剩余数据
                if (batch.Count > 0)
                {
                    await WriteBatchWithFallbackAsync(batch);
                }
            }
        }

        /// <summary>
        /// 批量写入 InfluxDB，失败时降级到本地文件。
        /// </summary>
        private async Task WriteBatchWithFallbackAsync(List<WriteItem> batch)
        {
            if (batch.Count == 0) return;

            // 按 Bucket 分组
            var groups = batch.GroupBy(item => item.Bucket);

            foreach (var group in groups)
            {
                var bucket = group.Key;
                var points = group.Select(item => item.Point).ToList();

                if (_writeApi == null)
                {
                    // InfluxDB 不可用，直接降级到文件
                    await WriteToFallbackFileAsync(points, bucket);
                    continue;
                }

                try
                {
                    var config = _configService.GetInfluxDbConfig();
                    await _writeApi.WritePointsAsync(points, bucket, config.Org);
                    _logger.LogDebug("InfluxDB 写入成功: {Count} 条 → {Bucket}", points.Count, bucket);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "InfluxDB 写入失败，降级到本地文件: {Bucket}", bucket);
                    await WriteToFallbackFileAsync(points, bucket);
                }
            }
        }

        /// <summary>
        /// 降级写入本地文件（InfluxDB Line Protocol 格式，每行一条）。
        /// </summary>
        private async Task WriteToFallbackFileAsync(List<PointData> points, string bucket)
        {
            try
            {
                var dir = Path.GetDirectoryName(ConfigPaths.InfluxFallbackPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var lines = points.Select(p => p.ToLineProtocol());
                await System.IO.File.AppendAllLinesAsync(ConfigPaths.InfluxFallbackPath, lines);
                _logger.LogDebug("降级写入本地文件: {Count} 条 → {Path}", points.Count, ConfigPaths.InfluxFallbackPath);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "降级写入本地文件失败: {Path}", ConfigPaths.InfluxFallbackPath);
            }
        }

        // === BuildPoint 方法 ===

        /// <summary>
        /// 构建 KNX 报文日志 PointData。
        /// </summary>
        private PointData BuildPoint_TelegramLog(TelegramLogEntry entry)
        {
            return PointData.Measurement(TelegramLogMeasurement.Name)
                .Tag(TelegramLogMeasurement.TagGatewayId, entry.GatewayId ?? string.Empty)
                .Tag(TelegramLogMeasurement.TagDirection, entry.Direction ?? "in")
                .Tag(TelegramLogMeasurement.TagSourceAddr, entry.SourceAddress ?? string.Empty)
                .Tag(TelegramLogMeasurement.TagDestAddr, entry.DestinationAddress ?? string.Empty)
                .Field(TelegramLogMeasurement.FieldRawData, entry.RawData ?? string.Empty)
                .Field(TelegramLogMeasurement.FieldDecodedValue, entry.DecodedValue ?? string.Empty)
                .Field(TelegramLogMeasurement.FieldDptType, entry.DptType ?? string.Empty)
                .Timestamp(entry.Timestamp, WritePrecision.Ms);
        }

        /// <summary>
        /// 构建能耗记录 PointData。
        /// </summary>
        private PointData BuildPoint_Energy(EnergyRecord record)
        {
            return PointData.Measurement(EnergyConsumptionMeasurement.Name)
                .Tag(EnergyConsumptionMeasurement.TagMeterId, record.MeterId ?? string.Empty)
                .Tag(EnergyConsumptionMeasurement.TagLocation, record.Location ?? string.Empty)
                .Tag(EnergyConsumptionMeasurement.TagDeviceType, record.DeviceType ?? string.Empty)
                .Tag(EnergyConsumptionMeasurement.TagDataSource, record.DataSource.ToString())
                .Field(EnergyConsumptionMeasurement.FieldValue, record.Value)
                .Field(EnergyConsumptionMeasurement.FieldUnit, record.Unit ?? "kWh")
                .Timestamp(record.Timestamp, WritePrecision.Ms);
        }

        /// <summary>
        /// 构建设备状态 PointData。
        /// </summary>
        private PointData BuildPoint_Status(DevicePoint point, string status)
        {
            return PointData.Measurement(DeviceStatusMeasurement.Name)
                .Tag(DeviceStatusMeasurement.TagPointId, point.Id ?? string.Empty)
                .Tag(DeviceStatusMeasurement.TagDeviceType, point.DeviceType.ToString())
                .Tag(DeviceStatusMeasurement.TagLocation, point.LocationPath ?? string.Empty)
                .Field(DeviceStatusMeasurement.FieldValue, point.CurrentValue ?? string.Empty)
                .Field(DeviceStatusMeasurement.FieldStatus, status ?? string.Empty)
                .Timestamp(DateTime.UtcNow, WritePrecision.Ms);
        }

        // === Flux 结果映射 ===

        /// <summary>
        /// 将 Flux 查询结果映射到类型 T 的列表。
        /// 使用反射按列名匹配属性（大小写不敏感）。
        /// </summary>
        private List<T> MapFluxResults<T>(List<FluxTable> tables) where T : class, new()
        {
            var results = new List<T>();
            var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .ToDictionary(p => p.Name.ToLowerInvariant(), p => p);

            foreach (var table in tables)
            {
                foreach (var record in table.Records)
                {
                    var item = new T();
                    foreach (var kv in record.Values)
                    {
                        var key = kv.Key.ToLowerInvariant();
                        if (properties.TryGetValue(key, out var prop) && kv.Value != null)
                        {
                            try
                            {
                                var value = Convert.ChangeType(kv.Value, prop.PropertyType);
                                prop.SetValue(item, value);
                            }
                            catch
                            {
                                // 类型转换失败，跳过
                            }
                        }
                    }
                    results.Add(item);
                }
            }

            return results;
        }

        /// <summary>
        /// 释放资源。
        /// </summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            try
            {
                _cts.Cancel();
                _writeChannel.Writer.TryComplete();
                _consumerTask.Wait(TimeSpan.FromSeconds(5));
            }
            catch
            {
                // 忽略释放异常
            }

            _client?.Dispose();
            _cts.Dispose();
        }
    }
}
