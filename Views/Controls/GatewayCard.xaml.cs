using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace KnxDebugger.Views.Controls
{
    /// <summary>
    /// 网关卡片控件 — 显示单个网关的状态和操作按钮。
    /// 通过 DependencyProperty 暴露数据，状态指示灯颜色根据 Status 属性自动变化。
    /// </summary>
    public partial class GatewayCard : UserControl
    {
        // ═══════════════════════════════════════════════════════════════
        // Dependency Properties
        // ═══════════════════════════════════════════════════════════════

        public static readonly DependencyProperty GatewayIdProperty =
            DependencyProperty.Register(nameof(GatewayId), typeof(string), typeof(GatewayCard),
                new PropertyMetadata(string.Empty));

        public static readonly DependencyProperty GatewayNameProperty =
            DependencyProperty.Register(nameof(GatewayName), typeof(string), typeof(GatewayCard),
                new PropertyMetadata("--", OnDisplayChanged));

        public static readonly DependencyProperty IpAddressProperty =
            DependencyProperty.Register(nameof(IpAddress), typeof(string), typeof(GatewayCard),
                new PropertyMetadata("--", OnDisplayChanged));

        public static readonly DependencyProperty ConnectionModeProperty =
            DependencyProperty.Register(nameof(ConnectionMode), typeof(string), typeof(GatewayCard),
                new PropertyMetadata("--", OnDisplayChanged));

        public static readonly DependencyProperty StatusProperty =
            DependencyProperty.Register(nameof(Status), typeof(string), typeof(GatewayCard),
                new PropertyMetadata("Disconnected", OnStatusChanged));

        public static readonly DependencyProperty ActiveConnectionsProperty =
            DependencyProperty.Register(nameof(ActiveConnections), typeof(int), typeof(GatewayCard),
                new PropertyMetadata(0, OnConnectionsChanged));

        public static readonly DependencyProperty MaxConnectionsProperty =
            DependencyProperty.Register(nameof(MaxConnections), typeof(int), typeof(GatewayCard),
                new PropertyMetadata(10, OnConnectionsChanged));

        // ═══════════════════════════════════════════════════════════════
        // Property Wrappers
        // ═══════════════════════════════════════════════════════════════

        public string GatewayId
        {
            get => (string)GetValue(GatewayIdProperty);
            set => SetValue(GatewayIdProperty, value);
        }

        public string GatewayName
        {
            get => (string)GetValue(GatewayNameProperty);
            set => SetValue(GatewayNameProperty, value);
        }

        public string IpAddress
        {
            get => (string)GetValue(IpAddressProperty);
            set => SetValue(IpAddressProperty, value);
        }

        public string ConnectionMode
        {
            get => (string)GetValue(ConnectionModeProperty);
            set => SetValue(ConnectionModeProperty, value);
        }

        public string Status
        {
            get => (string)GetValue(StatusProperty);
            set => SetValue(StatusProperty, value);
        }

        public int ActiveConnections
        {
            get => (int)GetValue(ActiveConnectionsProperty);
            set => SetValue(ActiveConnectionsProperty, value);
        }

        public int MaxConnections
        {
            get => (int)GetValue(MaxConnectionsProperty);
            set => SetValue(MaxConnectionsProperty, value);
        }

        // ═══════════════════════════════════════════════════════════════
        // 事件（路由到父页面）
        // ═══════════════════════════════════════════════════════════════

        /// <summary>请求连接网关</summary>
        public event Action<string>? ConnectRequested;

        /// <summary>请求断开网关</summary>
        public event Action<string>? DisconnectRequested;

        /// <summary>请求编辑网关</summary>
        public event Action<string>? EditRequested;

        /// <summary>请求删除网关</summary>
        public event Action<string>? DeleteRequested;

        // ═══════════════════════════════════════════════════════════════
        // 构造
        // ═══════════════════════════════════════════════════════════════

        public GatewayCard()
        {
            InitializeComponent();
        }

        // ═══════════════════════════════════════════════════════════════
        // 属性变更回调
        // ═══════════════════════════════════════════════════════════════

        /// <summary>显示文本更新</summary>
        private static void OnDisplayChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is GatewayCard card)
                card.UpdateDisplay();
        }

        /// <summary>状态变更 — 更新指示灯颜色</summary>
        private static void OnStatusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is GatewayCard card)
            {
                card.UpdateDisplay();
                card.UpdateStatusIndicator();
            }
        }

        /// <summary>连接数变更 — 更新负载条</summary>
        private static void OnConnectionsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is GatewayCard card)
                card.UpdateLoadBar();
        }

        // ═══════════════════════════════════════════════════════════════
        // UI 更新
        // ═══════════════════════════════════════════════════════════════

        private void UpdateDisplay()
        {
            txtGatewayName.Text = GatewayName;
            txtIpAddress.Text = IpAddress;
            txtConnectionMode.Text = ConnectionMode;
        }

        /// <summary>根据 Status 属性更新指示灯颜色</summary>
        private void UpdateStatusIndicator()
        {
            Color color;
            string statusLower = (Status ?? "Disconnected").ToLowerInvariant();

            if (statusLower.Contains("connected"))
                color = Color.FromRgb(0x00, 0xcc, 0x66); // 绿色
            else if (statusLower.Contains("connecting"))
                color = Color.FromRgb(0xff, 0xcc, 0x00); // 黄色
            else if (statusLower.Contains("error"))
                color = Color.FromRgb(0xe9, 0x45, 0x60); // 红色
            else
                color = Color.FromRgb(0x55, 0x55, 0x77); // 灰色

            statusIndicator.Fill = new SolidColorBrush(color);

            // 按钮可用性
            bool isConnected = statusLower.Contains("connected") && !statusLower.Contains("dis");
            btnConnect.IsEnabled = !isConnected;
            btnDisconnect.IsEnabled = isConnected;
        }

        /// <summary>更新负载条和连接数文本</summary>
        private void UpdateLoadBar()
        {
            int max = MaxConnections > 0 ? MaxConnections : 1;
            double percent = (double)ActiveConnections / max * 100;

            txtConnections.Text = $"{ActiveConnections}/{MaxConnections}";
            loadBar.Value = percent;
            txtLoadPercent.Text = $"{percent:F0}%";

            // 负载过高时变红
            if (percent > 80)
                loadBar.Foreground = (Brush)Application.Current.Resources["Brand.Danger"];
            else if (percent > 60)
                loadBar.Foreground = (Brush)Application.Current.Resources["Brand.Warning"];
            else
                loadBar.Foreground = (Brush)Application.Current.Resources["Brand.Primary"];
        }

        // ═══════════════════════════════════════════════════════════════
        // 按钮事件
        // ═══════════════════════════════════════════════════════════════

        private void BtnConnect_Click(object sender, RoutedEventArgs e)
        {
            ConnectRequested?.Invoke(GatewayId);
        }

        private void BtnDisconnect_Click(object sender, RoutedEventArgs e)
        {
            DisconnectRequested?.Invoke(GatewayId);
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            EditRequested?.Invoke(GatewayId);
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            DeleteRequested?.Invoke(GatewayId);
        }
    }
}
