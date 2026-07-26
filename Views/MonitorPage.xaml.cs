using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;
using Knx.Falcon;
using Microsoft.Win32;

namespace KnxDebugger.Views
{
    public partial class MonitorPage : UserControl, IRefreshable
    {
        private readonly KnxService _knx;
        private readonly LogService _logger;
        private readonly ObservableCollection<BusLogEntry> _busLogs = new();
        private bool _paused = false;
        private string _sourceFilter = string.Empty;

        private static readonly string[] _colKeys =
        {
            "Col.Timestamp", "Col.Source", "Col.Destination", "Col.EventType",
            "Col.Value", "Col.Dpt", "Col.Priority", "Col.HopCount", "Col.RawHex"
        };

        public MonitorPage(KnxService knx, LogService logger)
        {
            _knx = knx;
            _logger = logger;

            InitializeComponent();
            dgBusLogs.ItemsSource = _busLogs;
            _knx.GroupMessageReceived += OnGroupMessageReceived;
            RefreshColumnHeaders();
        }

        private void OnGroupMessageReceived(GroupEventArgs e)
        {
            if (_paused) return;

            var entry = new BusLogEntry
            {
                Timestamp = DateTime.Now.ToString("HH:mm:ss.fff"),
                Source = e.SourceAddress.ToString(),
                Destination = e.DestinationAddress.ToString(),
                EventType = e.EventType.ToString(),
                Value = KnxService.FormatGroupValue(e.Value, ""),
                Dpt = "",
                Priority = e.MessagePriority.ToString(),
                HopCount = e.HopCount.ToString(),
                RawHex = BitConverter.ToString(e.Value?.Value ?? Array.Empty<byte>())
            };

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!string.IsNullOrEmpty(_sourceFilter) &&
                    !entry.Source.Contains(_sourceFilter, StringComparison.OrdinalIgnoreCase))
                    return;

                _busLogs.Add(entry);
                if (_busLogs.Count > 2000)
                    _busLogs.RemoveAt(0);

                if (dgBusLogs.Items.Count > 0)
                    dgBusLogs.ScrollIntoView(dgBusLogs.Items[dgBusLogs.Items.Count - 1]);
            }));
        }

        private void TxtFilterSource_TextChanged(object sender, TextChangedEventArgs e)
        {
            _sourceFilter = txtFilterSource.Text?.Trim() ?? string.Empty;
        }

        private void BtnPauseLog_Click(object sender, RoutedEventArgs e)
        {
            _paused = !_paused;
            btnPauseLog.Content = _paused ? Loc.Get("Btn.ResumeScroll") : Loc.Get("Btn.PauseScroll");
        }

        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            _busLogs.Clear();
        }

        private void BtnExportLog_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = Loc.Get("Filter.Csv"), FileName = "bus_log.csv" };
            if (dlg.ShowDialog() == true)
            {
                var sb = new StringBuilder();
                sb.AppendLine("Timestamp,Source,Destination,EventType,Value,Dpt,Priority,HopCount,RawHex");
                foreach (var log in _busLogs)
                {
                    sb.AppendLine($"{log.Timestamp},{log.Source},{log.Destination},{log.EventType},{log.Value},{log.Dpt},{log.Priority},{log.HopCount},{log.RawHex}");
                }
                File.WriteAllText(dlg.FileName, sb.ToString(), System.Text.Encoding.UTF8);
            }
        }

        public void RefreshLanguage()
        {
            btnPauseLog.Content = _paused ? Loc.Get("Btn.ResumeScroll") : Loc.Get("Btn.PauseScroll");
            RefreshColumnHeaders();
        }

        private void RefreshColumnHeaders()
        {
            if (dgBusLogs.Columns.Count == 0) return;
            for (int i = 0; i < dgBusLogs.Columns.Count && i < _colKeys.Length; i++)
                dgBusLogs.Columns[i].Header = Loc.Get(_colKeys[i]);
        }
    }
}
