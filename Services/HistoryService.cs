using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Threading;
using KnxDebugger.Models;
using Newtonsoft.Json;

using DeviceType = WeijingControl.Core.Models.DeviceType;
namespace KnxDebugger.Services
{
    /// <summary>
    /// 历史记录服务 — 管理设备状态变更历史记录。
    /// 内存缓存 + 每 5 秒或 100 条批量刷写到按天 JSON 文件。
    /// </summary>
    public class HistoryService
    {
        private readonly List<HistoryRecord> _cache = new List<HistoryRecord>();
        private readonly object _lock = new object();
        private readonly DispatcherTimer _flushTimer;
        private readonly string _historyDir;

        private const int FlushThreshold = 100;
        private static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(5);

        /// <summary>
        /// 构造函数
        /// </summary>
        public HistoryService()
        {
            _historyDir = ConfigPaths.HistoryDir;

            _flushTimer = new DispatcherTimer
            {
                Interval = FlushInterval
            };
            _flushTimer.Tick += (s, e) => Flush();
            _flushTimer.Start();
        }

        /// <summary>记录一条历史记录</summary>
        public void Record(HistoryRecord record)
        {
            if (record == null) return;

            lock (_lock)
            {
                _cache.Add(record);
                if (_cache.Count >= FlushThreshold)
                {
                    FlushInternal();
                }
            }
        }

        /// <summary>批量刷写缓存到文件</summary>
        public void Flush()
        {
            lock (_lock)
            {
                FlushInternal();
            }
        }

        private void FlushInternal()
        {
            if (_cache.Count == 0) return;

            try
            {
                Directory.CreateDirectory(_historyDir);

                // 按日期分组
                var grouped = _cache.GroupBy(r => r.Timestamp.Substring(0, 10));
                foreach (var group in grouped)
                {
                    string dateStr = group.Key;
                    string filePath = Path.Combine(_historyDir, $"{dateStr}.json");

                    // 加载已有记录
                    List<HistoryRecord> existing = new List<HistoryRecord>();
                    if (File.Exists(filePath))
                    {
                        string json = File.ReadAllText(filePath, Encoding.UTF8);
                        existing = JsonConvert.DeserializeObject<List<HistoryRecord>>(json) ?? new List<HistoryRecord>();
                    }

                    // 追加新记录
                    existing.AddRange(group);

                    // 保存
                    string output = JsonConvert.SerializeObject(existing, Formatting.Indented);
                    File.WriteAllText(filePath, output, Encoding.UTF8);
                }

                _cache.Clear();
            }
            catch (Exception ex)
            {
                App.WriteLog($"[HistoryService.Flush] {ex.Message}");
            }
        }

        /// <summary>
        /// 查询历史记录
        /// </summary>
        /// <param name="pointName">设备名称筛选（空表示全部）</param>
        /// <param name="area">区域筛选（空表示全部）</param>
        /// <param name="start">开始日期</param>
        /// <param name="end">结束日期</param>
        /// <returns>筛选后的历史记录列表</returns>
        public List<HistoryRecord> Query(string pointName, string area, DateTime start, DateTime end)
        {
            var results = new List<HistoryRecord>();

            try
            {
                if (!Directory.Exists(_historyDir)) return results;

                // 遍历日期范围内的文件
                for (DateTime date = start.Date; date <= end.Date; date = date.AddDays(1))
                {
                    string filePath = Path.Combine(_historyDir, $"{date:yyyy-MM-dd}.json");
                    if (!File.Exists(filePath)) continue;

                    string json = File.ReadAllText(filePath, Encoding.UTF8);
                    var records = JsonConvert.DeserializeObject<List<HistoryRecord>>(json);
                    if (records == null) continue;

                    foreach (var record in records)
                    {
                        // 时间范围筛选
                        if (DateTime.TryParse(record.Timestamp, out var ts))
                        {
                            if (ts < start || ts > end.AddDays(1)) continue;
                        }

                        // 设备名称筛选
                        if (!string.IsNullOrEmpty(pointName) &&
                            !record.PointName.Contains(pointName, StringComparison.OrdinalIgnoreCase))
                            continue;

                        // 区域筛选（需要在设备点位中查找）
                        if (!string.IsNullOrEmpty(area))
                        {
                            // HistoryRecord 不存储 Area，跳过区域筛选
                            // 实际使用时可在页面层根据 DevicePointService 过滤
                        }

                        results.Add(record);
                    }
                }
            }
            catch (Exception ex)
            {
                App.WriteLog($"[HistoryService.Query] {ex.Message}");
            }

            return results;
        }

        /// <summary>导出历史记录到 CSV 文件</summary>
        public void ExportCsv(string filePath, List<HistoryRecord> records)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Timestamp,PointName,GroupAddress,Value,DptType,DeviceType");
            foreach (var r in records)
            {
                sb.AppendLine($"{EscapeCsv(r.Timestamp)},{EscapeCsv(r.PointName)},{EscapeCsv(r.GroupAddress)},{EscapeCsv(r.Value)},{EscapeCsv(r.DptType)},{EscapeCsv(r.DeviceType)}");
            }
            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        private static string EscapeCsv(string field)
        {
            if (string.IsNullOrEmpty(field)) return "";
            if (field.Contains(',') || field.Contains('"') || field.Contains('\n'))
                return $"\"{field.Replace("\"", "\"\"")}\"";
            return field;
        }
    }
}
