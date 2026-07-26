using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KnxDebugger.Models;
using KnxDebugger.ViewModels;

namespace KnxDebugger.Views.Controls
{
    /// <summary>
    /// 设备控件 UserControl —— 按 <see cref="WidgetKind"/> 通过
    /// <see cref="WidgetTemplateSelector"/> 选择对应 DataTemplate 渲染。
    /// 设计模式下可拖拽（更新 <see cref="WidgetViewModel.SetPosition"/>）；
    /// 点击选中（触发 <see cref="WidgetSelected"/> 供状态条联动）。
    /// </summary>
    public partial class DeviceWidget : UserControl
    {
        /// <summary>选中本控件事件（供父级 ControlPage 联动状态条）</summary>
        public event Action<WidgetViewModel> WidgetSelected;

        private bool _dragging;
        private Point _dragStart;
        private UIElement _dragPanel;

        public DeviceWidget()
        {
            InitializeComponent();
        }

        /// <summary>Slider 松手时下发等级（DimLight / Curtain）</summary>
        private void Slider_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is Slider sl && sl.DataContext is WidgetViewModel vm)
            {
                vm.SetLevelCommand.Execute(sl.Value);
            }
        }

        /// <summary>设计模式下左键按下：选中 + 开始拖拽</summary>
        private void RootBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is not WidgetViewModel vm) return;

            // 选中
            WidgetSelected?.Invoke(vm);

            if (App.Permissions.IsDesignMode && !vm.Locked)
            {
                _dragging = true;
                // 定位 ItemsControl 的画布面板（ContentPresenter 的父级）
                var container = VisualTreeHelper.GetParent(this) as FrameworkElement;
                _dragPanel = container != null ? VisualTreeHelper.GetParent(container) as UIElement : null;
                Point start = _dragPanel != null ? e.GetPosition(_dragPanel) : e.GetPosition(this);
                _dragStart = start;
                RootBorder.CaptureMouse();
                e.Handled = true; // 阻止画布平移
            }
        }

        private void RootBorder_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_dragging)
            {
                _dragging = false;
                _dragPanel = null;
                RootBorder.ReleaseMouseCapture();
                e.Handled = true;
            }
        }

        private void RootBorder_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging || DataContext is not WidgetViewModel vm) return;
            var panel = _dragPanel ?? this;
            Point p = e.GetPosition(panel);
            double nx = vm.X + (p.X - _dragStart.X);
            double ny = vm.Y + (p.Y - _dragStart.Y);
            vm.SetPosition(nx, ny);
            _dragStart = p;
        }
    }

    /// <summary>
    /// 按 <see cref="WidgetViewModel.Kind"/> 选择渲染模板的选择器。
    /// Light 与 Switch 共用 LightTemplate。
    /// </summary>
    public class WidgetTemplateSelector : DataTemplateSelector
    {
        public override DataTemplate SelectTemplate(object item, DependencyObject container)
        {
            if (item is WidgetViewModel vm && container is FrameworkElement fe)
            {
                string key = vm.Kind switch
                {
                    WidgetKind.Light => "LightTemplate",
                    WidgetKind.Switch => "LightTemplate",
                    WidgetKind.DimLight => "DimLightTemplate",
                    WidgetKind.Curtain => "CurtainTemplate",
                    WidgetKind.AC => "ACTemplate",
                    WidgetKind.FanCoil => "FanCoilTemplate",
                    WidgetKind.Sensor => "SensorTemplate",
                    WidgetKind.Rgbcw => "RgbcwTemplate",
                    WidgetKind.Meter => "MeterTemplate",
                    WidgetKind.Presence => "PresenceTemplate",
                    WidgetKind.AirQuality => "AirQualityTemplate",
                    WidgetKind.Scene => "SceneTemplate",
                    _ => "LightTemplate"
                };
                return fe.FindResource(key) as DataTemplate;
            }
            return null;
        }
    }
}
