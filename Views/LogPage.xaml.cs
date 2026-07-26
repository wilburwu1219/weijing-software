using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;
using Microsoft.Win32;
using ClosedXML.Excel;

namespace KnxDebugger.Views
{
    public partial class LogPage : UserControl, IRefreshable
    {
        private readonly LogService _logger;
        private bool _paused = false;

        private static readonly string[] _colKeys =
        {
            "LogMgmt.ColTime", "LogMgmt.ColCategory", "LogMgmt.ColLevel", "LogMgmt.ColMessage"
        };

        public LogPage(LogService logger)
        {
            _logger = logger;

            InitializeComponent();

            // 填充筛选下拉
            cmbCategory.Items.Add(Loc.Get("LogMgmt.AllTypes"));
            cmbCategory.Items.Add("System");
            cmbCategory.Items.Add("Bus");
            cmbCategory.SelectedIndex = 0;

            cmbLevel.Items.Add(Loc.Get("LogMgmt.AllLevels"));
            cmbLevel.Items.Add("Info");
            cmbLevel.Items.Add("Warning");
            cmbLevel.Items.Add("Error");
            cmbLevel.SelectedIndex = 0;

            // 绑定日志
            dgLogs.ItemsSource = _logger.Logs;

            // 订阅新日志
            _logger.OnLogAdded += OnLogAdded;

            txtKeyword.TextChanged += (s, e) => ApplyFilter();

            RefreshColumnHeaders();
        }

        private void OnLogAdded(LogEntry entry)
        {
            if (_paused) return;
            // ObservableCollection 自动更新 UI，只需滚动到底部
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (dgLogs.Items.Count > 0)
                    dgLogs.ScrollIntoView(dgLogs.Items[dgLogs.Items.Count - 1]);
            }));
        }

        private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            LogCategory? cat = null;
            LogLevel? lvl = null;

            if (cmbCategory.SelectedIndex > 0)
                cat = (LogCategory)(cmbCategory.SelectedIndex - 1);

            if (cmbLevel.SelectedIndex > 0)
                lvl = (LogLevel)(cmbLevel.SelectedIndex - 1);

            string keyword = txtKeyword.Text?.Trim() ?? string.Empty;

            if (!cat.HasValue && !lvl.HasValue && string.IsNullOrEmpty(keyword))
            {
                dgLogs.ItemsSource = _logger.Logs;
            }
            else
            {
                var filtered = _logger.Filter(cat, lvl, DateTime.Today, DateTime.MaxValue, keyword);
                dgLogs.ItemsSource = filtered;
            }
        }

        private void BtnQuery_Click(object sender, RoutedEventArgs e)
        {
            ApplyFilter();
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = "CSV|*.csv", FileName = "logs.csv" };
            if (dlg.ShowDialog() == true)
            {
                var entries = dgLogs.ItemsSource.Cast<LogEntry>().ToList();
                _logger.Export(dlg.FileName, entries);
            }
        }

        private void BtnExportExcel_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = "Excel|*.xlsx", FileName = "logs.xlsx" };
            if (dlg.ShowDialog() == true)
            {
                var entries = dgLogs.ItemsSource.Cast<LogEntry>().ToList();
                using var wb = new XLWorkbook();
                var ws = wb.Worksheets.Add("Logs");
                var headers = new[] { "Time", "Category", "Level", "Message" };
                for (int c = 0; c < headers.Length; c++) ws.Cell(1, c + 1).Value = headers[c];
                int r = 2;
                foreach (var item in entries)
                {
                    ws.Cell(r, 1).Value = item.Timestamp;
                    ws.Cell(r, 2).Value = item.Category.ToString();
                    ws.Cell(r, 3).Value = item.Level.ToString();
                    ws.Cell(r, 4).Value = item.Message;
                    r++;
                }
                wb.SaveAs(dlg.FileName);
                MessageBox.Show("已导出 " + entries.Count + " 条日志到 " + dlg.FileName, "导出", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnPause_Click(object sender, RoutedEventArgs e)
        {
            _paused = !_paused;
            btnPause.Content = _paused ? Loc.Get("LogMgmt.Resume") : Loc.Get("LogMgmt.Pause");
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            _logger.Clear();
        }

        public void RefreshLanguage()
        {
            // 重建筛选下拉
            string selCat = cmbCategory.SelectedIndex > 0 ? cmbCategory.SelectedItem.ToString() : null;
            string selLvl = cmbLevel.SelectedIndex > 0 ? cmbLevel.SelectedItem.ToString() : null;

            cmbCategory.Items.Clear();
            cmbCategory.Items.Add(Loc.Get("LogMgmt.AllTypes"));
            cmbCategory.Items.Add("System");
            cmbCategory.Items.Add("Bus");
            cmbCategory.SelectedIndex = selCat != null ? cmbCategory.Items.IndexOf(selCat) : 0;

            cmbLevel.Items.Clear();
            cmbLevel.Items.Add(Loc.Get("LogMgmt.AllLevels"));
            cmbLevel.Items.Add("Info");
            cmbLevel.Items.Add("Warning");
            cmbLevel.Items.Add("Error");
            cmbLevel.SelectedIndex = selLvl != null ? cmbLevel.Items.IndexOf(selLvl) : 0;

            btnPause.Content = _paused ? Loc.Get("LogMgmt.Resume") : Loc.Get("LogMgmt.Pause");

            RefreshColumnHeaders();
        }

        private void RefreshColumnHeaders()
        {
            if (dgLogs.Columns.Count == 0) return;
            for (int i = 0; i < dgLogs.Columns.Count && i < _colKeys.Length; i++)
                dgLogs.Columns[i].Header = Loc.Get(_colKeys[i]);
        }
    }
}
