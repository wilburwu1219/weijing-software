using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Knx.Falcon;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger.Views
{
    /// <summary>
    /// 记录页面 — 双 Tab 显示操作记录和离线记录。
    /// 对应 DEMO 的 record.html。
    /// </summary>
    public partial class RecordPage : UserControl, IRefreshable
    {
        private readonly LogService _logger;
        private readonly KnxService _knx;
        private readonly ObservableCollection<OperationRecord> _operationRecords = new ObservableCollection<OperationRecord>();
        private readonly ObservableCollection<OfflineRecord> _offlineRecords = new ObservableCollection<OfflineRecord>();
        private readonly DispatcherTimer _refreshTimer;

        public RecordPage(LogService logger, KnxService knx)
        {
            _logger = logger;
            _knx = knx;

            InitializeComponent();

            dgOperation.ItemsSource = _operationRecords;
            dgOffline.ItemsSource = _offlineRecords;

            // 订阅日志事件
            _logger.OnLogAdded += OnLogAdded;

            // 订阅连接状态变化（用于离线记录）
            _knx.ConnectionStateChanged += OnConnectionStateChanged;

            // 初始加载已有日志
            LoadExistingLogs();

            // 每 3 秒刷新操作记录
            _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _refreshTimer.Tick += (s, e) => RefreshOperationRecords();
            _refreshTimer.Start();
        }

        // ===================== 操作记录 ====================

        private void LoadExistingLogs()
        {
            foreach (var entry in _logger.Logs)
            {
                AddOperationRecord(entry);
            }
        }

        private void OnLogAdded(LogEntry entry)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                AddOperationRecord(entry);
            }));
        }

        private void AddOperationRecord(LogEntry entry)
        {
            // 只记录系统类操作日志，不记录 KNX 总线通信日志
            if (entry.Category != LogCategory.System) return;

            _operationRecords.Insert(0, new OperationRecord
            {
                Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Ip = GetLocalIpAddress(),
                User = "admin",
                Type = entry.Level.ToString(),
                Event = entry.Message
            });

            // 限制最大记录数
            while (_operationRecords.Count > 500)
            {
                _operationRecords.RemoveAt(_operationRecords.Count - 1);
            }
        }

        private void RefreshOperationRecords()
        {
            // 定时器触发时可做额外刷新（当前为占位）
        }

        // ===================== 离线记录 ====================

        private void OnConnectionStateChanged(string stateName, BusConnectionState state)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _offlineRecords.Insert(0, new OfflineRecord
                {
                    Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    Ip = GetLocalIpAddress(),
                    Status = state == BusConnectionState.Connected
                        ? Loc.Get("Status.Connected")
                        : Loc.Get("Status.Disconnected")
                });

                while (_offlineRecords.Count > 200)
                {
                    _offlineRecords.RemoveAt(_offlineRecords.Count - 1);
                }
            }));
        }

        // ===================== 导出 ====================

        private void BtnExportOperation_Click(object sender, RoutedEventArgs e)
        {
            ExportRecords(_operationRecords.ToList(), "operation");
        }

        private void BtnExportOffline_Click(object sender, RoutedEventArgs e)
        {
            ExportOfflineRecords(_offlineRecords.ToList());
        }

        private void ExportRecords(List<OperationRecord> records, string prefix)
        {
            if (records.Count == 0)
            {
                MessageBox.Show(Loc.Get("Record.NoData"), Loc.Get("Record.Title"), MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = Loc.Get("Filter.Csv"),
                FileName = $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };

            if (dlg.ShowDialog() == true)
            {
                try
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("Timestamp,IP,User,Type,Event");
                    foreach (var r in records)
                    {
                        sb.AppendLine($"{EscapeCsv(r.Timestamp)},{EscapeCsv(r.Ip)},{EscapeCsv(r.User)},{EscapeCsv(r.Type)},{EscapeCsv(r.Event)}");
                    }
                    File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
                    MessageBox.Show(Loc.GetText("Log.System.ExportLog", dlg.FileName), Loc.Get("Record.Title"),
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Loc.Get("Record.Title"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void ExportOfflineRecords(List<OfflineRecord> records)
        {
            if (records.Count == 0)
            {
                MessageBox.Show(Loc.Get("Record.NoData"), Loc.Get("Record.Title"), MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = Loc.Get("Filter.Csv"),
                FileName = $"offline_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };

            if (dlg.ShowDialog() == true)
            {
                try
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("Timestamp,IP,Status");
                    foreach (var r in records)
                    {
                        sb.AppendLine($"{EscapeCsv(r.Timestamp)},{EscapeCsv(r.Ip)},{EscapeCsv(r.Status)}");
                    }
                    File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
                    MessageBox.Show(Loc.GetText("Log.System.ExportLog", dlg.FileName), Loc.Get("Record.Title"),
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Loc.Get("Record.Title"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private static string EscapeCsv(string field)
        {
            if (string.IsNullOrEmpty(field)) return "";
            if (field.Contains(',') || field.Contains('"') || field.Contains('\n'))
                return $"\"{field.Replace("\"", "\"\"")}\"";
            return field;
        }

        private string GetLocalIpAddress()
        {
            try
            {
                var host = System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName());
                foreach (var addr in host.AddressList)
                {
                    if (addr.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                        !addr.ToString().StartsWith("169.254"))
                    {
                        return addr.ToString();
                    }
                }
            }
            catch { }
            return "127.0.0.1";
        }

        // ===================== IRefreshable ====================

        public void RefreshLanguage()
        {
            // DataGrid 列头通过 DynamicResource 自动刷新
            // 刷新离线记录中的状态文字
            foreach (var r in _offlineRecords)
            {
                // 状态文字在下次连接状态变化时更新
            }
        }
    }

    /// <summary>操作记录模型</summary>
    public class OperationRecord
    {
        public string Timestamp { get; set; }
        public string Ip { get; set; }
        public string User { get; set; }
        public string Type { get; set; }
        public string Event { get; set; }
    }

    /// <summary>离线记录模型</summary>
    public class OfflineRecord
    {
        public string Timestamp { get; set; }
        public string Ip { get; set; }
        public string Status { get; set; }
    }
}
