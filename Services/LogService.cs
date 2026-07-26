using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using KnxDebugger.Models;

namespace KnxDebugger.Services
{
    /// <summary>
    /// 统一日志服务 — 管理系统日志和总线日志。
    /// 提供 ObservableCollection 供 UI 绑定，支持筛选和导出。
    /// 线程安全：所有 UI 操作通过 Dispatcher.Invoke 执行。
    /// </summary>
    public class LogService
    {
        private const int MaxLogEntries = 5000;

        /// <summary>日志集合（UI 绑定）</summary>
        public ObservableCollection<LogEntry> Logs { get; } = new ObservableCollection<LogEntry>();

        /// <summary>日志添加事件</summary>
        public event Action<LogEntry> OnLogAdded;

        /// <summary>
        /// 记录日志
        /// </summary>
        /// <param name="category">日志类别</param>
        /// <param name="level">日志级别</param>
        /// <param name="message">日志消息</param>
        public void Log(LogCategory category, LogLevel level, string message)
        {
            var entry = new LogEntry
            {
                Timestamp = DateTime.Now.ToString("HH:mm:ss"),
                Category = category,
                Level = level,
                Message = message ?? string.Empty
            };

            Application.Current?.Dispatcher?.BeginInvoke(new Action(() =>
            {
                Logs.Add(entry);

                // 限制最大条数
                while (Logs.Count > MaxLogEntries)
                {
                    Logs.RemoveAt(0);
                }

                OnLogAdded?.Invoke(entry);
            }));
        }

        /// <summary>
        /// 订阅 KnxService 的 LogMessage 事件，自动捕获总线日志。
        /// 根据消息内容推断日志级别。
        /// </summary>
        public void SubscribeKnxLogs(KnxService knx)
        {
            knx.LogMessage += OnKnxLog;
        }

        /// <summary>
        /// KnxService.LogMessage 回调 — 推断级别并记录
        /// </summary>
        private void OnKnxLog(string message)
        {
            if (string.IsNullOrEmpty(message)) return;

            LogLevel level = LogLevel.Info;
            string lower = message.ToLowerInvariant();

            if (lower.Contains("失败") || lower.Contains("failed") || lower.Contains("error") || lower.Contains("错误"))
                level = LogLevel.Error;
            else if (lower.Contains("警告") || lower.Contains("warning"))
                level = LogLevel.Warning;

            Log(LogCategory.Bus, level, message);
        }

        /// <summary>
        /// 筛选日志
        /// </summary>
        /// <param name="cat">类别筛选（null 表示全部）</param>
        /// <param name="lvl">级别筛选（null 表示全部）</param>
        /// <param name="start">开始时间</param>
        /// <param name="end">结束时间</param>
        /// <param name="keyword">关键词筛选（空表示全部）</param>
        public List<LogEntry> Filter(LogCategory? cat, LogLevel? lvl, DateTime start, DateTime end, string keyword)
        {
            return Logs.Where(entry =>
            {
                // 类别筛选
                if (cat.HasValue && entry.Category != cat.Value) return false;

                // 级别筛选
                if (lvl.HasValue && entry.Level != lvl.Value) return false;

                // 时间筛选（基于 HH:mm:ss 格式，跨天时用今天日期）
                if (DateTime.TryParse($"{DateTime.Now:yyyy-MM-dd} {entry.Timestamp}", out var entryTime))
                {
                    if (entryTime < start || entryTime > end) return false;
                }

                // 关键词筛选
                if (!string.IsNullOrEmpty(keyword) &&
                    !entry.Message.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                    return false;

                return true;
            }).ToList();
        }

        /// <summary>导出日志到文本文件</summary>
        public void Export(string filePath, List<LogEntry> entries)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Timestamp,Category,Level,Message");
            foreach (var entry in entries)
            {
                sb.AppendLine($"{entry.Timestamp},{entry.Category},{entry.Level},{EscapeCsv(entry.Message)}");
            }
            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        /// <summary>清空日志</summary>
        public void Clear()
        {
            Logs.Clear();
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
