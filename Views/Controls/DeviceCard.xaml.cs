using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Threading.Tasks;
using KnxDebugger.Models;
using KnxDebugger.Services;

using DeviceType = WeijingControl.Core.Models.DeviceType;
namespace KnxDebugger.Views.Controls
{
    /// <summary>
    /// 设备卡片 UserControl（200×160）— 根据 DeviceType 渲染不同的控制控件。
    /// 控件值变化时调用 KnxService.WriteGroupValue 下发控制指令。
    /// 订阅 DevicePoint.PropertyChanged 刷新 CurrentValue 显示。
    /// </summary>
    public partial class DeviceCard : UserControl
    {
        private DevicePoint _point;
        private KnxService _knx;
        private bool _isConnected;
        private bool _suppressEvent = false; // 防止程序设置值时触发发送
        private bool _isBatchMode;
        private bool _isSelected;

        /// <summary>设备点位</summary>
        public DevicePoint DevicePoint
        {
            get => _point;
            set
            {
                if (_point != null)
                    _point.PropertyChanged -= OnPointPropertyChanged;
                _point = value;
                if (_point != null)
                    _point.PropertyChanged += OnPointPropertyChanged;
                RenderControl();
                UpdateStatusDisplay();
            }
        }

        /// <summary>KNX 总线服务</summary>
        public KnxService KnxService
        {
            get => _knx;
            set { _knx = value; UpdateControlEnabled(); }
        }

        /// <summary>是否已连接</summary>
        public bool IsConnected
        {
            get => _isConnected;
            set { _isConnected = value; UpdateControlEnabled(); }
        }

        /// <summary>是否处于批量选择模式</summary>
        public bool IsBatchMode
        {
            get => _isBatchMode;
            set
            {
                _isBatchMode = value;
                chkSelect.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                if (!value) _isSelected = false;
            }
        }

        /// <summary>是否被选中（批量模式下）</summary>
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                _isSelected = value;
                if (chkSelect.IsChecked != value)
                {
                    _suppressEvent = true;
                    chkSelect.IsChecked = value;
                    _suppressEvent = false;
                }
            }
        }

        /// <summary>选择状态变化事件</summary>
        public event Action<string, bool>? SelectionChanged;

        public DeviceCard()
        {
            InitializeComponent();
        }

        // ===================== 控件渲染 ====================

        /// <summary>根据 DeviceType 动态构建控制控件</summary>
        private void RenderControl()
        {
            controlPanel.Children.Clear();

            if (_point == null) return;

            txtDeviceName.Text = _point.Name ?? "--";

            switch (_point.DeviceType)
            {
                case DeviceType.Light:
                    RenderLight();
                    break;
                case DeviceType.Dimmer:
                    RenderDimmer();
                    break;
                case DeviceType.ColorTemp:
                    RenderColorTemp();
                    break;
                case DeviceType.Rgb:
                    RenderRgb();
                    break;
                case DeviceType.Hvac:
                    RenderHvac();
                    break;
                case DeviceType.FloorHeating:
                    RenderFloorHeating();
                    break;
                case DeviceType.FreshAir:
                    RenderFreshAir();
                    break;
                case DeviceType.Music:
                    RenderMusic();
                    break;
                case DeviceType.Sensor:
                    RenderSensor();
                    break;
                case DeviceType.Curtain:
                    RenderCurtain();
                    break;
                case DeviceType.FanCoil:
                    // 风机盘管温控 — 复用空调的 5 模式温控 UI（DPT 20.102）
                    RenderHvac();
                    break;
                case DeviceType.Presence:
                case DeviceType.AirQuality:
                    // 人体存在 / 空气质量 — 复用只读传感器显示
                    RenderSensor();
                    break;
            }

            UpdateControlEnabled();
        }

        /// <summary>Light — 大圆形开/关按钮，DPT 1.001</summary>
        private void RenderLight()
        {
            var btn = new Button
            {
                Width = 56, Height = 56,
                Content = "OFF",
                FontSize = 12, FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Cursor = Cursors.Hand,
                Tag = "light"
            };
            btn.Click += async (s, e) => await SendLightToggle(btn);
            controlPanel.Children.Add(btn);
        }

        /// <summary>Dimmer — Slider(0-100) + 百分比显示，DPT 5.001</summary>
        private void RenderDimmer()
        {
            var panel = new StackPanel { Orientation = Orientation.Vertical };
            var slider = new Slider
            {
                Minimum = 0, Maximum = 100, Value = 0,
                TickFrequency = 10, TickPlacement = TickPlacement.None,
                Margin = new Thickness(0, 4, 0, 0)
            };
            var label = new TextBlock
            {
                Text = "0%", Foreground = Brushes.White, FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            slider.ValueChanged += (s, e) => label.Text = $"{(int)slider.Value}%";
            slider.PreviewMouseLeftButtonUp += async (s, e) => await SendValue(((int)slider.Value).ToString());
            panel.Children.Add(slider);
            panel.Children.Add(label);
            controlPanel.Children.Add(panel);
        }

        /// <summary>ColorTemp — Slider(2700-6500K) + 标识，DPT 5.001</summary>
        private void RenderColorTemp()
        {
            var panel = new StackPanel { Orientation = Orientation.Vertical };
            var slider = new Slider
            {
                Minimum = 2700, Maximum = 6500, Value = 4000,
                TickFrequency = 500, TickPlacement = TickPlacement.None,
                Margin = new Thickness(0, 4, 0, 0)
            };
            var label = new TextBlock
            {
                Text = "4000K", Foreground = Brushes.White, FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            slider.ValueChanged += (s, e) => label.Text = $"{(int)slider.Value}K";
            slider.PreviewMouseLeftButtonUp += async (s, e) =>
            {
                // 2700-6500 映射到 0-255
                int kelvin = (int)slider.Value;
                int mapped = (int)Math.Round((kelvin - 2700) * 255.0 / 3800.0);
                await SendValue(mapped.ToString());
            };
            panel.Children.Add(slider);
            panel.Children.Add(label);
            controlPanel.Children.Add(panel);
        }

        /// <summary>Rgb — Border 色块 + Popup 颜色选择器，DPT 232.600</summary>
        private void RenderRgb()
        {
            var panel = new StackPanel { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Center };
            var colorBlock = new Border
            {
                Width = 80, Height = 36,
                Background = new SolidColorBrush(Color.FromRgb(0, 0, 0)),
                CornerRadius = new CornerRadius(4),
                BorderBrush = (Brush)Application.Current.Resources["Brand.Border"],
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Tag = "rgbcolor"
            };

            // Popup 颜色选择器
            var popup = new Popup { Placement = PlacementMode.Bottom, StaysOpen = false };
            var popupPanel = new StackPanel { Background = new SolidColorBrush(Color.FromRgb(0x0d, 0x0d, 0x1a)) };

            byte[] rgb = { 0, 0, 0 };
            for (int i = 0; i < 3; i++)
            {
                string channel = i == 0 ? "R" : (i == 1 ? "G" : "B");
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4) };
                row.Children.Add(new TextBlock { Text = channel, Foreground = Brushes.White, Width = 20, FontSize = 12 });
                var sl = new Slider { Minimum = 0, Maximum = 255, Width = 100, Tag = i };
                int idx = i;
                sl.ValueChanged += (s, e) =>
                {
                    rgb[idx] = (byte)sl.Value;
                    colorBlock.Background = new SolidColorBrush(Color.FromRgb(rgb[0], rgb[1], rgb[2]));
                };
                row.Children.Add(sl);
                popupPanel.Children.Add(row);
            }

            var btnApply = new Button
            {
                Content = Loc.Get("Common.Confirm"),
                Style = (Style)FindResource("PrimaryButton"),
                Margin = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            btnApply.Click += async (s, e) =>
            {
                await SendValue($"{rgb[0]},{rgb[1]},{rgb[2]}");
                popup.IsOpen = false;
            };
            popupPanel.Children.Add(btnApply);
            popup.Child = popupPanel;

            colorBlock.MouseDown += (s, e) => popup.IsOpen = true;
            panel.Children.Add(colorBlock);
            controlPanel.Children.Add(panel);
        }

        /// <summary>Hvac — 5 模式按钮组，DPT 20.102</summary>
        private void RenderHvac()
        {
            string[] modes = { "Auto", "Comfort", "Standby", "Economy", "Protection" };
            var panel = new WrapPanel { MaxWidth = 170 };
            for (int i = 0; i < modes.Length; i++)
            {
                int modeIdx = i;
                var btn = new Button
                {
                    Content = modes[i],
                    FontSize = 9,
                    Padding = new Thickness(4, 3, 4, 3),
                    Margin = new Thickness(2),
                    Style = (Style)FindResource("PrimaryButton"),
                    Cursor = Cursors.Hand
                };
                btn.Click += async (s, e) => await SendValue(modeIdx.ToString());
                panel.Children.Add(btn);
            }
            controlPanel.Children.Add(panel);
        }

        /// <summary>FloorHeating — Slider(16-30°C) + 数值显示，DPT 9.001</summary>
        private void RenderFloorHeating()
        {
            var panel = new StackPanel { Orientation = Orientation.Vertical };
            var slider = new Slider
            {
                Minimum = 16, Maximum = 30, Value = 22,
                TickFrequency = 1, TickPlacement = TickPlacement.None,
                Margin = new Thickness(0, 4, 0, 0)
            };
            var label = new TextBlock
            {
                Text = "22.0°C", Foreground = Brushes.White, FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            slider.ValueChanged += (s, e) => label.Text = $"{slider.Value:F1}°C";
            slider.PreviewMouseLeftButtonUp += async (s, e) => await SendValue(slider.Value.ToString("F1"));
            panel.Children.Add(slider);
            panel.Children.Add(label);
            controlPanel.Children.Add(panel);
        }

        /// <summary>FreshAir — 档位按钮组(1/2/3/Auto)，DPT 5.001</summary>
        private void RenderFreshAir()
        {
            string[] gears = { "1", "2", "3", "Auto" };
            int[] values = { 33, 66, 100, 0 };
            var panel = new WrapPanel { MaxWidth = 170 };
            for (int i = 0; i < gears.Length; i++)
            {
                int val = values[i];
                var btn = new Button
                {
                    Content = gears[i],
                    FontSize = 11,
                    Padding = new Thickness(8, 4, 8, 4),
                    Margin = new Thickness(2),
                    Style = (Style)FindResource("PrimaryButton"),
                    Cursor = Cursors.Hand
                };
                btn.Click += async (s, e) => await SendValue(val.ToString());
                panel.Children.Add(btn);
            }
            controlPanel.Children.Add(panel);
        }

        /// <summary>Music — ComboBox(音源1-4) + Slider(0-100%)，DPT 5.001</summary>
        private void RenderMusic()
        {
            var panel = new StackPanel { Orientation = Orientation.Vertical };
            var combo = new ComboBox
            {
                Style = (Style)FindResource("InputCombo"),
                Margin = new Thickness(0, 2, 0, 2),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            combo.Items.Add("Source 1");
            combo.Items.Add("Source 2");
            combo.Items.Add("Source 3");
            combo.Items.Add("Source 4");
            combo.SelectedIndex = 0;
            combo.SelectionChanged += async (s, e) =>
            {
                if (_suppressEvent) return;
                await SendValue(((combo.SelectedIndex + 1) * 25).ToString());
            };

            var slider = new Slider
            {
                Minimum = 0, Maximum = 100, Value = 0,
                TickFrequency = 10, TickPlacement = TickPlacement.None,
                Margin = new Thickness(0, 4, 0, 0)
            };
            var label = new TextBlock
            {
                Text = "0%", Foreground = Brushes.White, FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            slider.ValueChanged += (s, e) => label.Text = $"{(int)slider.Value}%";
            slider.PreviewMouseLeftButtonUp += async (s, e) => await SendValue(((int)slider.Value).ToString());

            panel.Children.Add(combo);
            panel.Children.Add(slider);
            panel.Children.Add(label);
            controlPanel.Children.Add(panel);
        }

        /// <summary>Sensor — TextBlock 只读 + 单位</summary>
        private void RenderSensor()
        {
            var label = new TextBlock
            {
                Text = _point.CurrentValue ?? "--",
                Foreground = (Brush)Application.Current.Resources["Brand.Primary"],
                FontSize = 16, FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            controlPanel.Children.Add(label);
        }

        /// <summary>Curtain — Slider(0-100%) + 开/关按钮，DPT 5.001</summary>
        private void RenderCurtain()
        {
            var panel = new StackPanel { Orientation = Orientation.Vertical };
            var slider = new Slider
            {
                Minimum = 0, Maximum = 100, Value = 0,
                TickFrequency = 10, TickPlacement = TickPlacement.None,
                Margin = new Thickness(0, 4, 0, 0)
            };
            slider.PreviewMouseLeftButtonUp += async (s, e) => await SendValue(((int)slider.Value).ToString());

            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var btnOpen = new Button { Content = "▲", FontSize = 14, Width = 36, Margin = new Thickness(2), Style = (Style)FindResource("PrimaryButton"), Cursor = Cursors.Hand };
            btnOpen.Click += async (s, e) => { slider.Value = 100; await SendValue("100"); };
            var btnClose = new Button { Content = "▼", FontSize = 14, Width = 36, Margin = new Thickness(2), Style = (Style)FindResource("PrimaryButton"), Cursor = Cursors.Hand };
            btnClose.Click += async (s, e) => { slider.Value = 0; await SendValue("0"); };

            btnPanel.Children.Add(btnOpen);
            btnPanel.Children.Add(btnClose);
            panel.Children.Add(slider);
            panel.Children.Add(btnPanel);
            controlPanel.Children.Add(panel);
        }

        // ===================== 值发送 ====================

        /// <summary>批量选择 CheckBox 变化</summary>
        private void ChkSelect_Changed(object sender, RoutedEventArgs e)
        {
            if (_suppressEvent) return;
            _isSelected = chkSelect.IsChecked == true;
            SelectionChanged?.Invoke(_point?.Id ?? string.Empty, _isSelected);
        }

        /// <summary>发送控制值到 KNX 总线</summary>
        private async Task SendValue(string value)
        {
            if (_knx == null || !_knx.IsConnected || _point == null) return;
            if (string.IsNullOrEmpty(_point.ControlAddress)) return;

            await _knx.WriteGroupValue(_point.ControlAddress, value, _point.DptType, "Low");
        }

        /// <summary>Light 开关切换</summary>
        private async Task SendLightToggle(Button btn)
        {
            bool isOn = btn.Content?.ToString() == "ON";
            string newValue = isOn ? "0" : "1";
            btn.Content = isOn ? "OFF" : "ON";
            btn.Background = isOn ?
                (Brush)Application.Current.Resources["Brand.Border"] :
                (Brush)Application.Current.Resources["Brand.Success"];

            await SendValue(newValue);
        }

        // ===================== 状态刷新 ====================

        /// <summary>DevicePoint.PropertyChanged 回调 — 刷新状态显示</summary>
        private void OnPointPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(DevicePoint.CurrentValue) ||
                e.PropertyName == nameof(DevicePoint.Name))
            {
                Dispatcher.BeginInvoke(new Action(() => UpdateStatusDisplay()));
            }
        }

        /// <summary>更新底部状态值显示</summary>
        private void UpdateStatusDisplay()
        {
            if (_point == null)
            {
                txtStatusValue.Text = "--";
                return;
            }

            txtDeviceName.Text = _point.Name ?? "--";

            if (string.IsNullOrEmpty(_point.CurrentValue))
            {
                // 只读类设备（传感器 / 人体存在 / 空气质量）无值时显示占位符
                bool isReadOnly = _point.DeviceType == DeviceType.Sensor
                    || _point.DeviceType == DeviceType.Presence
                    || _point.DeviceType == DeviceType.AirQuality;
                txtStatusValue.Text = isReadOnly ? "--" : "";
            }
            else
            {
                txtStatusValue.Text = _point.CurrentValue;
            }
        }

        /// <summary>根据连接状态启用/禁用所有控件</summary>
        private void UpdateControlEnabled()
        {
            bool enabled = _isConnected && _point != null && _point.Enabled;
            foreach (var child in controlPanel.Children)
            {
                if (child is Control ctrl)
                    ctrl.IsEnabled = enabled;
            }
        }
    }
}
