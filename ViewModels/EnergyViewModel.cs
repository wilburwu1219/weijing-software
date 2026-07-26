using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace KnxDebugger.ViewModels
{
    /// <summary>
    /// 能耗统计仪表板 ViewModel — 管理时间范围、日期、区域筛选和统计数据。
    /// </summary>
    public partial class EnergyViewModel : ObservableObject
    {
        // ═══════════════════════════════════════════════════════════════
        // 时间范围
        // ═══════════════════════════════════════════════════════════════

        /// <summary>时间范围：Daily / Monthly / Yearly</summary>
        [ObservableProperty]
        private string _timeRange = "Daily";

        /// <summary>选中的日期</summary>
        [ObservableProperty]
        private DateTime _selectedDate = DateTime.Today;

        /// <summary>选中的区域（空表示全部）</summary>
        [ObservableProperty]
        private string _selectedLocation = string.Empty;

        // ═══════════════════════════════════════════════════════════════
        // 概览卡片
        // ═══════════════════════════════════════════════════════════════

        /// <summary>总能耗</summary>
        [ObservableProperty]
        private double _totalKwh;

        /// <summary>峰值时段标签</summary>
        [ObservableProperty]
        private string _peakHourLabel = "--";

        /// <summary>峰值能耗值</summary>
        [ObservableProperty]
        private double _peakValue;

        /// <summary>平均值</summary>
        [ObservableProperty]
        private double _averageValue;

        /// <summary>比较值（同比/环比）</summary>
        [ObservableProperty]
        private string _comparisonText = "--";

        // ═══════════════════════════════════════════════════════════════
        // 图表数据
        // ═══════════════════════════════════════════════════════════════

        /// <summary>主图表数据</summary>
        [ObservableProperty]
        private ObservableCollection<ChartPoint> _chartData = new();

        /// <summary>分区域数据</summary>
        [ObservableProperty]
        private ObservableCollection<ChartPoint> _locationPieData = new();

        /// <summary>峰值时段数据</summary>
        [ObservableProperty]
        private ObservableCollection<ChartPoint> _peakHourData = new();

        /// <summary>明细列表</summary>
        [ObservableProperty]
        private ObservableCollection<DetailItem> _detailList = new();

        // ═══════════════════════════════════════════════════════════════
        // 状态
        // ═══════════════════════════════════════════════════════════════

        /// <summary>是否正在加载</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
        [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
        private bool _isLoading;

        // ═══════════════════════════════════════════════════════════════
        // Commands
        // ═══════════════════════════════════════════════════════════════

        /// <summary>刷新数据</summary>
        [RelayCommand(CanExecute = nameof(CanExecuteOperation))]
        private async Task RefreshAsync()
        {
            IsLoading = true;
            try
            {
                await Task.Delay(100); // 实际调用 EnergyStatisticsService
            }
            finally
            {
                IsLoading = false;
            }
        }

        /// <summary>导出报表</summary>
        [RelayCommand(CanExecute = nameof(CanExecuteOperation))]
        private async Task ExportAsync()
        {
            IsLoading = true;
            try
            {
                await Task.Delay(100); // 实际调用 EnergyReportGenerator
            }
            finally
            {
                IsLoading = false;
            }
        }

        /// <summary>切换时间范围</summary>
        [RelayCommand]
        private void SwitchTimeRange(string range)
        {
            TimeRange = range;
        }

        // ═══════════════════════════════════════════════════════════════
        // 辅助
        // ═══════════════════════════════════════════════════════════════

        private bool CanExecuteOperation() => !IsLoading;
    }

    /// <summary>图表数据点</summary>
    public class ChartPoint
    {
        public string Label { get; set; } = "";
        public double Value { get; set; }
    }

    /// <summary>明细数据项</summary>
    public class DetailItem
    {
        public string Label { get; set; } = "";
        public string Value { get; set; } = "";
        public string Percentage { get; set; } = "";
    }
}
