using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger.ViewModels
{
    /// <summary>
    /// 画布 ViewModel —— 负责缩放 / 平移 / 控件集合。
    /// <see cref="Scale"/> 限幅 [0.2, 4.0]；缩放以光标为锚点（数学上先补偿 Offset 再缩放）；
    /// 平移累加 <see cref="OffsetX"/> / <see cref="OffsetY"/>。
    /// RenderTransform = TransformGroup(ScaleTransform, TranslateTransform)（先缩放后平移）。
    /// </summary>
    public partial class CanvasViewModel : ObservableObject
    {
        private const double MinScale = 0.2;
        private const double MaxScale = 4.0;

        /// <summary>缩放比例（默认 1.0）</summary>
        [ObservableProperty]
        private double _scale = 1.0;

        /// <summary>平移 X（设备无关像素）</summary>
        [ObservableProperty]
        private double _offsetX;

        /// <summary>平移 Y</summary>
        [ObservableProperty]
        private double _offsetY;

        /// <summary>画布逻辑宽度</summary>
        [ObservableProperty]
        private double _canvasWidth = 1280;

        /// <summary>画布逻辑高度</summary>
        [ObservableProperty]
        private double _canvasHeight = 800;

        /// <summary>背景图路径（可选）</summary>
        [ObservableProperty]
        private string _backgroundImage = string.Empty;

        /// <summary>画布上设备控件集合</summary>
        [ObservableProperty]
        private ObservableCollection<WidgetViewModel> _widgets = new ObservableCollection<WidgetViewModel>();

        /// <summary>是否空画布（无组态时显示提示）</summary>
        [ObservableProperty]
        private bool _showEmptyHint = true;

        /// <summary>当前选中的控件（状态条显示其信息）</summary>
        [ObservableProperty]
        private WidgetViewModel _selectedWidget;

        /// <summary>是否全屏预览</summary>
        [ObservableProperty]
        private bool _isFullscreen;

        /// <summary>视图中心（逻辑坐标），由 View 在鼠标移动 / 尺寸变化时更新，工具栏缩放以此为中心</summary>
        [ObservableProperty]
        private double _viewCenterX;

        /// <summary>视图中心 Y</summary>
        [ObservableProperty]
        private double _viewCenterY;

        private readonly DevicePointService _devicePoints;
        private readonly KnxService _knx;

        public CanvasViewModel(DevicePointService devicePoints, KnxService knx)
        {
            _devicePoints = devicePoints;
            _knx = knx;
        }

        // ===================== 工具栏命令 =====================

        /// <summary>放大（以视图中心为锚点）</summary>
        [RelayCommand]
        private void ZoomIn() => ZoomTo(_viewCenterX, _viewCenterY, 1.2);

        /// <summary>缩小</summary>
        [RelayCommand]
        private void ZoomOut() => ZoomTo(_viewCenterX, _viewCenterY, 1.0 / 1.2);

        /// <summary>重置视图（缩放=1，平移=0）</summary>
        [RelayCommand]
        private void ResetView()
        {
            Scale = 1.0;
            OffsetX = 0;
            OffsetY = 0;
        }

        /// <summary>切换全屏预览</summary>
        [RelayCommand]
        private void Fullscreen() => IsFullscreen = !IsFullscreen;

        // ===================== 缩放 / 平移 =====================

        /// <summary>
        /// 以 (centerX, centerY) 为锚点缩放 factor 倍，保持该点屏幕位置不变。
        /// centerX/Y 为画布逻辑坐标（未经缩放/平移）。
        /// </summary>
        public void ZoomTo(double centerX, double centerY, double factor)
        {
            double old = Scale;
            double next = System.Math.Clamp(old * factor, MinScale, MaxScale);
            if (next == old) return;
            double oldOffsetX = OffsetX;
            double oldOffsetY = OffsetY;
            // 变换顺序：screen = scale * logical + offset（先缩放后平移）。
            // 锚定逻辑点 (centerX, centerY) 在缩放前后屏幕位置不变：
            //   next * center + OffsetX_new = old * center + OffsetX_old
            // => OffsetX_new = center * (old - next) + OffsetX_old
            OffsetX = centerX * (old - next) + oldOffsetX;
            OffsetY = centerY * (old - next) + oldOffsetY;
            Scale = next;
        }

        /// <summary>平移（屏幕像素增量）</summary>
        public void Pan(double dx, double dy)
        {
            OffsetX += dx;
            OffsetY += dy;
        }

        // ===================== 加载组态 =====================

        /// <summary>
        /// 加载一份 <see cref="ControlPageConfig"/> 到画布：重建 Widgets。
        /// 关联 DevicePoint（按 DevicePointId），初始化时读取其当前值。
        /// </summary>
        public void LoadConfig(ControlPageConfig cfg)
        {
            Widgets.Clear();
            SelectedWidget = null;

            if (cfg == null)
            {
                CanvasWidth = 1280;
                CanvasHeight = 800;
                BackgroundImage = string.Empty;
                ShowEmptyHint = true;
                return;
            }

            CanvasWidth = cfg.CanvasWidth > 0 ? cfg.CanvasWidth : 1280;
            CanvasHeight = cfg.CanvasHeight > 0 ? cfg.CanvasHeight : 800;
            BackgroundImage = cfg.BackgroundImage ?? string.Empty;

            if (cfg.Widgets == null || cfg.Widgets.Count == 0)
            {
                ShowEmptyHint = true;
                return;
            }

            ShowEmptyHint = false;
            foreach (var wc in cfg.Widgets)
            {
                DevicePoint dp = null;
                if (!string.IsNullOrEmpty(wc.DevicePointId))
                    dp = _devicePoints?.Points.FirstOrDefault(p => p.Id == wc.DevicePointId);
                var vm = new WidgetViewModel(wc, dp, _knx, cfg);
                vm.InitFromDevicePoint();
                Widgets.Add(vm);
            }
        }

        /// <summary>设置选中控件（仅供外部 View 调用，保持状态条联动）</summary>
        public void SelectWidget(WidgetViewModel vm)
        {
            if (SelectedWidget != null && SelectedWidget != vm)
                SelectedWidget.IsSelected = false;
            SelectedWidget = vm;
            if (vm != null) vm.IsSelected = true;
        }
    }
}
