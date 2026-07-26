using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KnxDebugger.Models;
using KnxDebugger.Services;
using KnxDebugger.Views.Controls;

using DeviceType = WeijingControl.Core.Models.DeviceType;
namespace KnxDebugger.Views
{
    /// <summary>
    /// 报表分析页面 — 按日期范围、区域、对象、功能类型筛选历史数据，
    /// 显示趋势图和数据表格。对应 DEMO 的 chart.html。
    /// </summary>
    public partial class ChartPage : UserControl, IRefreshable
    {
        private readonly HistoryService _history;
        private readonly DevicePointService _devicePoints;
        private List<HistoryRecord> _currentData = new List<HistoryRecord>();

        public ChartPage(HistoryService history, DevicePointService devicePoints)
        {
            _history = history;
            _devicePoints = devicePoints;

            InitializeComponent();

            // 默认日期范围：最近 7 天
            dpStart.SelectedDate = DateTime.Now.AddDays(-7);
            dpEnd.SelectedDate = DateTime.Now;

            LoadAreaFilter();
            LoadFunctionFilter();

            _devicePoints.PointsChanged += OnPointsChanged;
        }

        // ===================== 数据加载 ====================

        private void LoadAreaFilter()
        {
            cmbArea.Items.Clear();
            cmbArea.Items.Add(Loc.Get("Filter.All"));
            foreach (var area in _devicePoints.GetAreas())
            {
                cmbArea.Items.Add(area);
            }
            cmbArea.SelectedIndex = 0;
        }

        private void LoadFunctionFilter()
        {
            cmbFunction.Items.Clear();
            cmbFunction.Items.Add(Loc.Get("Filter.All"));
            foreach (DeviceType dt in Enum.GetValues(typeof(DeviceType)))
            {
                cmbFunction.Items.Add(Loc.Get($"DevType.{dt}"));
            }
            cmbFunction.SelectedIndex = 0;
        }

        private void LoadObjectFilter(string areaFilter)
        {
            cmbObject.Items.Clear();
            cmbObject.Items.Add(Loc.Get("Filter.All"));

            var points = _devicePoints.Points.AsEnumerable();
            if (!string.IsNullOrEmpty(areaFilter) && areaFilter != Loc.Get("Filter.All"))
            {
                points = points.Where(p => p.Area == areaFilter);
            }

            foreach (var point in points.Where(p => p.Enabled).OrderBy(p => p.Name))
            {
                cmbObject.Items.Add(point.Name);
            }
            cmbObject.SelectedIndex = 0;
        }

        // ===================== 事件处理 ====================

        private void OnPointsChanged()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                LoadAreaFilter();
            }));
        }

        private void CmbArea_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbArea.SelectedItem == null) return;
            string area = cmbArea.SelectedItem.ToString();
            LoadObjectFilter(area);
        }

        private void BtnQuery_Click(object sender, RoutedEventArgs e)
        {
            QueryData();
        }

        private void QueryData()
        {
            DateTime start = dpStart.SelectedDate ?? DateTime.Now.AddDays(-7);
            DateTime end = dpEnd.SelectedDate ?? DateTime.Now;

            // 结束日期加一天到当天结束
            end = end.Date.AddDays(1).AddSeconds(-1);

            string areaFilter = cmbArea.SelectedIndex > 0 ? cmbArea.SelectedItem.ToString() : "";
            string pointFilter = cmbObject.SelectedIndex > 0 ? cmbObject.SelectedItem.ToString() : "";
            string functionFilter = cmbFunction.SelectedIndex > 0 ? cmbFunction.SelectedItem.ToString() : "";

            // 查询历史数据
            var records = _history.Query(pointFilter, areaFilter, start, end);

            // 功能类型筛选
            if (!string.IsNullOrEmpty(functionFilter))
            {
                records = records.Where(r =>
                {
                    if (Enum.TryParse<DeviceType>(r.DeviceType, out var dt))
                        return Loc.Get($"DevType.{dt}") == functionFilter;
                    return false;
                }).ToList();
            }

            // 区域补充：HistoryRecord 不存储 Area，根据 PointName 查找 DevicePoint
            var enriched = records.Select(r =>
            {
                var point = _devicePoints.Points.FirstOrDefault(p => p.Name == r.PointName);
                return new ChartDataRow
                {
                    Timestamp = r.Timestamp,
                    Area = point?.Area ?? "—",
                    PointName = r.PointName,
                    DeviceType = string.IsNullOrEmpty(r.DeviceType) ? "—" :
                        (Enum.TryParse<DeviceType>(r.DeviceType, out var dt) ? Loc.Get($"DevType.{dt}") : r.DeviceType),
                    Value = r.Value
                };
            }).ToList();

            _currentData = records;

            // 绑定数据表
            dgData.ItemsSource = enriched;

            // 绑定趋势图 — 按 PointName 分组为多条折线
            var palette = new SolidColorBrush[]
            {
                (SolidColorBrush)Application.Current.Resources["Brand.Chart1"],
                (SolidColorBrush)Application.Current.Resources["Brand.Chart2"],
                (SolidColorBrush)Application.Current.Resources["Brand.Chart3"],
                (SolidColorBrush)Application.Current.Resources["Brand.Chart4"],
                (SolidColorBrush)Application.Current.Resources["Brand.Chart5"],
                (SolidColorBrush)Application.Current.Resources["Brand.Chart6"],
            };

            var chartSeries = records
                .Where(r => double.TryParse(r.Value, out _))
                .GroupBy(r => r.PointName)
                .Select((grp, idx) => new SeriesData
                {
                    Name = grp.Key,
                    Color = palette[idx % palette.Length],
                    Points = grp
                        .Where(r => DateTime.TryParse(r.Timestamp, out _))
                        .Select(r => (DateTime.Parse(r.Timestamp), double.Parse(r.Value)))
                        .OrderBy(t => t.Item1)
                        .ToList()
                })
                .ToList();

            trendChart.SetData(chartSeries);
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_currentData.Count == 0)
            {
                MessageBox.Show(Loc.Get("Chart.NoData"), Loc.Get("Chart.Title"), MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = Loc.Get("Filter.Csv"),
                FileName = $"chart_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };

            if (dlg.ShowDialog() == true)
            {
                try
                {
                    _history.ExportCsv(dlg.FileName, _currentData);
                    MessageBox.Show(Loc.GetText("Log.System.ExportLog", dlg.FileName), Loc.Get("Chart.Title"),
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Loc.Get("Chart.Title"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        // ===================== IRefreshable ====================

        public void RefreshLanguage()
        {
            LoadAreaFilter();
            LoadFunctionFilter();
            // 重新加载对象筛选
            if (cmbArea.SelectedItem != null)
                LoadObjectFilter(cmbArea.SelectedItem.ToString());

            // 刷新 DataGrid 列头
            foreach (var col in dgData.Columns)
            {
                col.Header = col.Header; // 触发刷新
            }
        }
    }

    /// <summary>图表数据行（用于 DataGrid 绑定）</summary>
    public class ChartDataRow
    {
        public string Timestamp { get; set; }
        public string Area { get; set; }
        public string PointName { get; set; }
        public string DeviceType { get; set; }
        public string Value { get; set; }
    }
}
