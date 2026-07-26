using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;
using KnxDebugger.Views.Controls;
using WeijingControl.Core.Energy;
using WeijingControl.Core.InfluxDb;

namespace KnxDebugger.Views
{
    /// <summary>
    /// 能耗统计仪表板页面 — 日/月/年统计 + 图表 + 分区域 + 明细。
    /// 调用 EnergyStatisticsService 获取数据，EnergyChart 控件渲染图表。
    /// </summary>
    public partial class EnergyPage : UserControl, IRefreshable
    {
        private readonly EnergyStatisticsService _statsService;
        private readonly EnergyReportGenerator _reportGenerator;
        private readonly LogService _logger;

        /// <summary>明细数据项</summary>
        public class DetailItem
        {
            public string Label { get; set; } = "";
            public string Value { get; set; } = "";
            public string Percentage { get; set; } = "";
        }

        public EnergyPage(
            EnergyStatisticsService statsService,
            EnergyReportGenerator reportGenerator,
            LogService logger)
        {
            _statsService = statsService ?? throw new ArgumentNullException(nameof(statsService));
            _reportGenerator = reportGenerator ?? throw new ArgumentNullException(nameof(reportGenerator));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            InitializeComponent();
            dpDate.SelectedDate = DateTime.Today;
        }

        // ===================== 数据加载 ====================

        /// <summary>刷新数据</summary>
        public async Task RefreshDataAsync()
        {
            var date = dpDate.SelectedDate ?? DateTime.Today;
            string location = cmbLocation.SelectedItem?.ToString() ?? "";

            try
            {
                if (rbDaily.IsChecked == true)
                    await LoadDailyAsync(date, location);
                else if (rbMonthly.IsChecked == true)
                    await LoadMonthlyAsync(date.Year, date.Month, location);
                else
                    await LoadYearlyAsync(date.Year, location);
            }
            catch (Exception ex)
            {
                _logger.Log(LogCategory.System, LogLevel.Error, $"能耗数据加载失败: {ex.Message}");
            }
        }

        /// <summary>加载日统计</summary>
        private async Task LoadDailyAsync(DateTime date, string location)
        {
            txtChartTitle.Text = Loc.Get("Energy.DailyChart");

            dynamic stats = await _statsService.GetDailyStatisticsAsync(date, location);

            // 概览卡片
            txtTotalKwh.Text = ((double)stats.totalKwh).ToString("F1");
            txtPeakHour.Text = $"{(int)stats.peakHour:00}:00";
            txtPeakValue.Text = $"{(double)stats.peakValue:F1} kWh";
            txtAverage.Text = ((double)stats.totalKwh / 24).ToString("F1");
            txtComparisonLabel.Text = Loc.Get("Energy.HourlyAverage");

            // 主图表 — 24小时折线图
            var hourly = (IEnumerable<dynamic>)stats.hourlyBreakdown;
            var points = hourly.Select(h => new ChartPoint
            {
                Label = (string)h.label,
                Value = (double)h.value
            }).ToList();
            mainChart.DataPoints = new System.Collections.ObjectModel.ObservableCollection<ChartPoint>(points);
            mainChart.XAxisLabels = points.Select(p => p.Label).ToList();
            mainChart.YAxisTitle = "kWh";

            // 明细表格
            var details = hourly.Select(h => new DetailItem
            {
                Label = (string)h.label,
                Value = ((double)h.value).ToString("F2"),
                Percentage = ((double)stats.totalKwh > 0
                    ? ((double)h.value / (double)stats.totalKwh * 100).ToString("F1") + "%" : "0%")
            }).ToList();
            dgDetails.ItemsSource = details;
            colDetailLabel.Header = Loc.Get("Energy.ColHour");
        }

        /// <summary>加载月统计</summary>
        private async Task LoadMonthlyAsync(int year, int month, string location)
        {
            txtChartTitle.Text = Loc.Get("Energy.MonthlyChart");

            dynamic stats = await _statsService.GetMonthlyStatisticsAsync(year, month, location);

            txtTotalKwh.Text = ((double)stats.totalKwh).ToString("F1");
            txtPeakHour.Text = $"{(int)stats.peakDay:00}";
            txtPeakValue.Text = $"{(double)stats.peakDayValue:F1} kWh";
            txtAverage.Text = ((double)stats.averageDailyKwh).ToString("F1");
            txtComparisonLabel.Text = Loc.Get("Energy.DailyAverage");

            var daily = (IEnumerable<dynamic>)stats.dailyBreakdown;
            var points = daily.Select(d => new ChartPoint
            {
                Label = (string)d.date,
                Value = (double)d.value
            }).ToList();
            mainChart.DataPoints = new System.Collections.ObjectModel.ObservableCollection<ChartPoint>(points);
            mainChart.XAxisLabels = points.Select(p => p.Label).ToList();
            mainChart.YAxisTitle = "kWh";

            var details = daily.Select(d => new DetailItem
            {
                Label = (string)d.date,
                Value = ((double)d.value).ToString("F2"),
                Percentage = ((double)stats.totalKwh > 0
                    ? ((double)d.value / (double)stats.totalKwh * 100).ToString("F1") + "%" : "0%")
            }).ToList();
            dgDetails.ItemsSource = details;
            colDetailLabel.Header = Loc.Get("Energy.ColDay");
        }

        /// <summary>加载年统计</summary>
        private async Task LoadYearlyAsync(int year, string location)
        {
            txtChartTitle.Text = Loc.Get("Energy.YearlyChart");

            dynamic stats = await _statsService.GetYearlyStatisticsAsync(year, location);

            txtTotalKwh.Text = ((double)stats.totalKwh).ToString("F1");
            txtPeakHour.Text = $"{(int)stats.peakMonth:00}";
            txtPeakValue.Text = $"{(double)stats.peakMonthValue:F1} kWh";
            txtAverage.Text = ((double)stats.averageMonthlyKwh).ToString("F1");
            txtComparisonLabel.Text = Loc.Get("Energy.MonthlyAverage");

            var monthly = (IEnumerable<dynamic>)stats.monthlyBreakdown;
            var points = monthly.Select(m => new ChartPoint
            {
                Label = (string)m.label,
                Value = (double)m.value
            }).ToList();
            mainChart.DataPoints = new System.Collections.ObjectModel.ObservableCollection<ChartPoint>(points);
            mainChart.XAxisLabels = points.Select(p => p.Label).ToList();
            mainChart.YAxisTitle = "kWh";

            var details = monthly.Select(m => new DetailItem
            {
                Label = (string)m.label,
                Value = ((double)m.value).ToString("F2"),
                Percentage = ((double)stats.totalKwh > 0
                    ? ((double)m.value / (double)stats.totalKwh * 100).ToString("F1") + "%" : "0%")
            }).ToList();
            dgDetails.ItemsSource = details;
            colDetailLabel.Header = Loc.Get("Energy.ColMonth");
        }

        /// <summary>加载分区域和峰值数据</summary>
        private async Task LoadLocationAndPeakAsync(DateTime date, string location)
        {
            try
            {
                // 分区域
                dynamic locData = await _statsService.GetByLocationAsync(date);
                var locPoints = ((IEnumerable<dynamic>)locData.locations).Select(l => new ChartPoint
                {
                    Label = (string)l.location,
                    Value = (double)l.totalKwh
                }).ToList();
                locationChart.DataPoints = new System.Collections.ObjectModel.ObservableCollection<ChartPoint>(locPoints);
                locationChart.XAxisLabels = locPoints.Select(p => p.Label).ToList();

                // 峰值时段
                dynamic peakData = await _statsService.GetPeakHoursAsync(date, location);
                var peakPoints = ((IEnumerable<dynamic>)peakData.hourlyRanking).Select(h => new ChartPoint
                {
                    Label = (string)h.label,
                    Value = (double)h.value
                }).ToList();
                peakChart.DataPoints = new System.Collections.ObjectModel.ObservableCollection<ChartPoint>(peakPoints);
                peakChart.XAxisLabels = peakPoints.Select(p => p.Label).ToList();
            }
            catch (Exception ex)
            {
                _logger.Log(LogCategory.System, LogLevel.Warning, $"分区域/峰值数据加载失败: {ex.Message}");
            }
        }

        // ===================== 事件处理 ====================

        private async void TimeRange_Changed(object sender, RoutedEventArgs e)
        {
            await RefreshDataAsync();
            var date = dpDate.SelectedDate ?? DateTime.Today;
            await LoadLocationAndPeakAsync(date, cmbLocation.SelectedItem?.ToString() ?? "");
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await RefreshDataAsync();
            var date = dpDate.SelectedDate ?? DateTime.Today;
            await LoadLocationAndPeakAsync(date, cmbLocation.SelectedItem?.ToString() ?? "");
        }

        private async void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            var date = dpDate.SelectedDate ?? DateTime.Today;
            string location = cmbLocation.SelectedItem?.ToString() ?? "";

            try
            {
                string csv;
                string fileName;

                if (rbDaily.IsChecked == true)
                {
                    csv = await _reportGenerator.GenerateDailyReportAsync(date, location: location);
                    fileName = $"energy_daily_{date:yyyyMMdd}.csv";
                }
                else if (rbMonthly.IsChecked == true)
                {
                    csv = await _reportGenerator.GenerateMonthlyReportAsync(date.Year, date.Month, location: location);
                    fileName = $"energy_monthly_{date.Year}{date.Month:D2}.csv";
                }
                else
                {
                    csv = await _reportGenerator.GenerateYearlyReportAsync(date.Year, location: location);
                    fileName = $"energy_yearly_{date.Year}.csv";
                }

                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = fileName,
                    Filter = "CSV (*.csv)|*.csv",
                    DefaultExt = ".csv"
                };

                if (dialog.ShowDialog() == true)
                {
                    await System.IO.File.WriteAllTextAsync(dialog.FileName, csv);
                    _logger.Log(LogCategory.System, LogLevel.Info, $"能耗报表已导出: {dialog.FileName}");
                }
            }
            catch (Exception ex)
            {
                _logger.Log(LogCategory.System, LogLevel.Error, $"报表导出失败: {ex.Message}");
                MessageBox.Show($"{Loc.Get("Energy.ExportError")}: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ===================== IRefreshable ====================

        public void RefreshLanguage()
        {
            // DynamicResource 自动更新
        }
    }
}
