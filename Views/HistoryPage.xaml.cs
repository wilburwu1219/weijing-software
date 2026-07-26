using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KnxDebugger.Models;
using KnxDebugger.Services;
using KnxDebugger.Views.Controls;
using Microsoft.Win32;

namespace KnxDebugger.Views
{
    public partial class HistoryPage : UserControl, IRefreshable
    {
        private readonly HistoryService _history;
        private readonly DevicePointService _devicePoints;
        private List<HistoryRecord> _currentResults = new List<HistoryRecord>();

        private static readonly string[] _colKeys =
        {
            "Hist.ColTime", "Hist.ColName", "Hist.ColAddr", "Hist.ColValue", "Hist.ColDpt"
        };

        public HistoryPage(HistoryService history, DevicePointService devicePoints)
        {
            _history = history;
            _devicePoints = devicePoints;

            InitializeComponent();

            dpStart.SelectedDate = DateTime.Today.AddDays(-7);
            dpEnd.SelectedDate = DateTime.Today;

            RefreshColumnHeaders();
        }

        private void BtnQuery_Click(object sender, RoutedEventArgs e)
        {
            DateTime start = dpStart.SelectedDate ?? DateTime.Today.AddDays(-7);
            DateTime end = dpEnd.SelectedDate ?? DateTime.Today;
            string pointName = txtPointName.Text?.Trim() ?? string.Empty;
            string area = string.Empty;

            _currentResults = _history.Query(pointName, area, start, end.AddDays(1));
            dgRecords.ItemsSource = _currentResults;

            // 构建趋势图数据
            BuildChart();
        }

        private void BuildChart()
        {
            // 找到数值型记录（DPT 9.x 温度等）
            var numericRecords = _currentResults
                .Where(r => r.DptType != null && r.DptType.Contains("9."))
                .ToList();

            if (numericRecords.Count == 0)
            {
                trendChart.Clear();
                return;
            }

            // 按设备名称分组
            var grouped = numericRecords.GroupBy(r => r.PointName);
            var colors = new SolidColorBrush[]
            {
                (SolidColorBrush)Application.Current.Resources["Brand.Chart1"],
                (SolidColorBrush)Application.Current.Resources["Brand.Chart2"],
                (SolidColorBrush)Application.Current.Resources["Brand.Chart3"],
                (SolidColorBrush)Application.Current.Resources["Brand.Chart4"],
                (SolidColorBrush)Application.Current.Resources["Brand.Chart5"],
            };
            var seriesList = new List<SeriesData>();
            int ci = 0;

            foreach (var group in grouped)
            {
                var series = new SeriesData
                {
                    Name = group.Key,
                    Color = colors[ci % colors.Length],
                    Points = new List<(DateTime time, double value)>()
                };

                foreach (var rec in group)
                {
                    if (DateTime.TryParse(rec.Timestamp, out var dt) && double.TryParse(rec.Value, out var val))
                    {
                        series.Points.Add((dt, val));
                    }
                }

                if (series.Points.Count > 0)
                    seriesList.Add(series);
                ci++;
            }

            trendChart.SetData(seriesList);
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_currentResults.Count == 0) return;
            var dlg = new SaveFileDialog { Filter = Loc.Get("Filter.Csv"), FileName = "history.csv" };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    _history.ExportCsv(dlg.FileName, _currentResults);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        public void RefreshLanguage()
        {
            RefreshColumnHeaders();
        }

        private void RefreshColumnHeaders()
        {
            if (dgRecords.Columns.Count == 0) return;
            for (int i = 0; i < dgRecords.Columns.Count && i < _colKeys.Length; i++)
                dgRecords.Columns[i].Header = Loc.Get(_colKeys[i]);
        }
    }
}
