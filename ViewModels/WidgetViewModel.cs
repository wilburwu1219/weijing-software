using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger.ViewModels
{
    /// <summary>
    /// 画布上单个设备控件的 ViewModel —— 包装 <see cref="WidgetConfig"/> 并关联 <see cref="DevicePoint"/>。
    /// <see cref="CurrentState"/> / <see cref="IsOn"/> / <see cref="Value"/> 随 KNX 报文刷新（经 ControlPageViewModel 路由）；
    /// <see cref="ToggleCommand"/> / <see cref="SetLevelCommand"/> / <see cref="SetModeCommand"/> 路由到 <see cref="KnxService.WriteGroupValue"/>。
    /// </summary>
    public partial class WidgetViewModel : ObservableObject
    {
        private readonly WidgetConfig _config;
        private readonly DevicePoint _devicePoint;
        private readonly KnxService _knx;
        private readonly ControlPageConfig _pageConfig;

        /// <summary>构造：关联配置、设备点位、KNX 服务与所属页面配置（用于位置持久化）</summary>
        public WidgetViewModel(WidgetConfig config, DevicePoint point, KnxService knx, ControlPageConfig pageConfig)
        {
            _config = config;
            _devicePoint = point;
            _knx = knx;
            _pageConfig = pageConfig;
        }

        /// <summary>控件 ID（来自配置）</summary>
        public string Id => _config.Id;

        /// <summary>控件类别</summary>
        public WidgetKind Kind => _config.Kind;

        /// <summary>X 坐标（双向绑定到画布容器）</summary>
        [ObservableProperty]
        private double _x = 0;

        /// <summary>Y 坐标</summary>
        [ObservableProperty]
        private double _y = 0;

        /// <summary>设计宽度</summary>
        public double Width => _config.Width;

        /// <summary>设计高度</summary>
        public double Height => _config.Height;

        /// <summary>旋转角度</summary>
        public double Rotation => _config.Rotation;

        /// <summary>Z 层级</summary>
        public int ZIndex => _config.ZIndex;

        /// <summary>是否锁定（设计模式不可拖拽）</summary>
        public bool Locked => _config.Locked;

        /// <summary>显示标签</summary>
        [ObservableProperty]
        private string _label = string.Empty;

        /// <summary>是否开（Light / Switch 等开关类）</summary>
        [ObservableProperty]
        private bool _isOn;

        /// <summary>数值（DimLight / Curtain 0-100）</summary>
        [ObservableProperty]
        private double _value;

        /// <summary>当前状态文本（随报文更新）</summary>
        [ObservableProperty]
        private string _currentState = "--";

        /// <summary>是否选中（点击控件时由 View 设置）</summary>
        [ObservableProperty]
        private bool _isSelected;

        /// <summary>是否只读（传感器 / 电表 / 人体存在 / 空气质量 / 场景）</summary>
        [ObservableProperty]
        private bool _isReadOnly;

        /// <summary>关联设备点位（Scene 为 null）</summary>
        public DevicePoint DevicePoint => _devicePoint;

        /// <summary>控制组地址</summary>
        public string ControlAddress => _devicePoint?.ControlAddress;

        /// <summary>状态组地址（用于匹配 KNX 报文）</summary>
        public string StatusAddress => _devicePoint?.StatusAddress;

        /// <summary>DPT 类型</summary>
        public string DptType => _devicePoint?.DptType ?? string.Empty;

        /// <summary>
        /// 用关联设备点位的初始状态 / 名称初始化。
        /// </summary>
        public void InitFromDevicePoint()
        {
            _label = string.IsNullOrEmpty(_config.Label)
                ? (_devicePoint?.Name ?? "未命名")
                : _config.Label;
            OnPropertyChanged(nameof(Label));

            IsReadOnly = Kind == WidgetKind.Sensor
                || Kind == WidgetKind.Presence
                || Kind == WidgetKind.AirQuality
                || Kind == WidgetKind.Meter
                || Kind == WidgetKind.Scene;

            _x = _config.X;
            _y = _config.Y;
            OnPropertyChanged(nameof(X));
            OnPropertyChanged(nameof(Y));

            if (_devicePoint != null && !string.IsNullOrEmpty(_devicePoint.CurrentValue))
            {
                UpdateFromValue(_devicePoint.CurrentValue);
            }
        }

        /// <summary>用一条 KNX 报文值刷新控件状态显示</summary>
        public void UpdateFromValue(string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            CurrentState = value;

            if (Kind == WidgetKind.Light || Kind == WidgetKind.Switch)
            {
                IsOn = value == "1" || value.Equals("true", System.StringComparison.OrdinalIgnoreCase);
            }
            else if (Kind == WidgetKind.DimLight || Kind == WidgetKind.Curtain)
            {
                if (double.TryParse(value, out var v))
                    Value = v;
            }
        }

        /// <summary>开关切换（Light / Switch）</summary>
        [RelayCommand(CanExecute = nameof(CanToggle))]
        private async Task ToggleAsync()
        {
            if (_devicePoint == null) return;
            bool next = !IsOn;
            IsOn = next;
            await SendValue(next ? "1" : "0");
        }

        private bool CanToggle() =>
            (_devicePoint != null)
            && !string.IsNullOrEmpty(_devicePoint.ControlAddress)
            && (Kind == WidgetKind.Light || Kind == WidgetKind.Switch);

        /// <summary>设置等级 / 开合度（DimLight / Curtain），0-100</summary>
        [RelayCommand(CanExecute = nameof(CanSetLevel))]
        private async Task SetLevelAsync(double level)
        {
            if (_devicePoint == null) return;
            Value = level;
            await SendValue(((int)System.Math.Round(level)).ToString());
        }

        private bool CanSetLevel(double level) =>
            (_devicePoint != null)
            && !string.IsNullOrEmpty(_devicePoint.ControlAddress)
            && (Kind == WidgetKind.DimLight || Kind == WidgetKind.Curtain);

        /// <summary>设置模式（AC / FanCoil），参数为模式索引字符串</summary>
        [RelayCommand(CanExecute = nameof(CanSetMode))]
        private async Task SetModeAsync(object mode)
        {
            if (_devicePoint == null || mode == null) return;
            await SendValue(mode.ToString());
        }

        private bool CanSetMode(object mode) =>
            (_devicePoint != null)
            && !string.IsNullOrEmpty(_devicePoint.ControlAddress)
            && (Kind == WidgetKind.AC || Kind == WidgetKind.FanCoil);

        /// <summary>触发场景（Scene 类）</summary>
        [RelayCommand(CanExecute = nameof(CanScene))]
        private void Scene()
        {
            App.WriteLog($"[场景] 触发：{Label}");
        }

        private bool CanScene() => Kind == WidgetKind.Scene;

        /// <summary>下发控制值到 KNX 总线</summary>
        private async Task SendValue(string value)
        {
            if (_knx == null || !_knx.IsConnected || _devicePoint == null) return;
            if (string.IsNullOrEmpty(_devicePoint.ControlAddress)) return;
            await _knx.WriteGroupValue(_devicePoint.ControlAddress, value, _devicePoint.DptType, "Low");
        }

        /// <summary>设计模式拖拽更新位置（同时写回配置以便持久化）</summary>
        public void SetPosition(double x, double y)
        {
            _x = x;
            _y = y;
            _config.X = x;
            _config.Y = y;
            OnPropertyChanged(nameof(X));
            OnPropertyChanged(nameof(Y));
        }
    }
}
