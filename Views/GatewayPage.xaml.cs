using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Services;
using KnxDebugger.Views.Controls;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models;
using WeijingControl.Core.Models.Enums;

namespace KnxDebugger.Views
{
    /// <summary>
    /// 网关管理页面 — 多网关仪表盘、状态监控、负载均衡。
    /// 订阅 GatewayEventBus.GatewayStateChanged 实时更新卡片状态。
    /// </summary>
    public partial class GatewayPage : UserControl, IRefreshable
    {
        private readonly GatewayManager _gatewayManager;
        private readonly GatewayEventBus _eventBus;
        private List<IKnxGateway> _gateways = new();

        public GatewayPage(GatewayManager gatewayManager, GatewayEventBus eventBus)
        {
            _gatewayManager = gatewayManager ?? throw new ArgumentNullException(nameof(gatewayManager));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));

            InitializeComponent();

            _eventBus.GatewayStateChanged += OnGatewayStateChanged;

            LoadGateways();
        }

        // ===================== 数据加载 ====================

        /// <summary>加载网关列表并渲染卡片</summary>
        private void LoadGateways()
        {
            _gateways = _gatewayManager.GetAllGateways()?.ToList() ?? new List<IKnxGateway>();
            RenderGatewayCards();
            UpdateStatusBar();
        }

        /// <summary>渲染网关卡片</summary>
        private void RenderGatewayCards()
        {
            gatewayCardsPanel.Children.Clear();

            foreach (var gw in _gateways)
            {
                var config = gw.Config;
                var card = new GatewayCard
                {
                    GatewayId = gw.Id,
                    GatewayName = gw.Name,
                    IpAddress = config != null ? $"{config.IpAddress}:{config.Port}" : "--",
                    ConnectionMode = config?.ConnectionMode.ToString() ?? "Tunneling",
                    Status = _gatewayManager.GetGateway(gw.Id)?.Status.ToString() ?? "Unknown",
                    ActiveConnections = _gatewayManager.GetGateway(gw.Id)?.ActiveConnectionCount ?? 0,
                    MaxConnections = 10,
                    Margin = new Thickness(0, 0, 12, 12)
                };
                card.ConnectRequested += OnCardConnectRequested;
                card.DisconnectRequested += OnCardDisconnectRequested;
                card.EditRequested += OnCardEditRequested;
                card.DeleteRequested += OnCardDeleteRequested;
                gatewayCardsPanel.Children.Add(card);
            }

            if (_gateways.Count == 0)
            {
                var empty = new TextBlock
                {
                    Text = Loc.Get("Brand.Gateway.Empty"),
                    Foreground = new System.Windows.Media.SolidColorBrush(
                        System.Windows.Media.Color.FromRgb(0x88, 0x88, 0xaa)),
                    FontSize = 16,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 60, 0, 0)
                };
                gatewayCardsPanel.Children.Add(empty);
            }
        }

        /// <summary>更新底部状态栏</summary>
        private void UpdateStatusBar()
        {
            int total = _gateways.Count;
            int connected = 0;
            int totalConnections = 0;

            foreach (var gw in _gateways)
            {
                var status = _gatewayManager.GetGateway(gw.Id)?.Status ?? GatewayStatus.Disconnected;
                if (status == GatewayStatus.Connected)
                {
                    connected++;
                    totalConnections += _gatewayManager.GetGateway(gw.Id)?.ActiveConnectionCount ?? 0;
                }
            }

            txtTotalGateways.Text = $"{Loc.Get("Brand.Gateway.Total")}: {total}";
            txtConnectedGateways.Text = $"{Loc.Get("Brand.Gateway.Connected")}: {connected}";
            txtTotalConnections.Text = $"{Loc.Get("Brand.Gateway.Connections")}: {totalConnections}";

            double avgLoad = total > 0 ? (double)totalConnections / (total * 10) * 100 : 0;
            txtLoadSummary.Text = $"{Loc.Get("Brand.Gateway.Load")}: {avgLoad:F1}%";
        }

        // ===================== 事件处理 ====================

        /// <summary>添加网关</summary>
        private void BtnAddGateway_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new GatewayEditDialog
            {
                Title = Loc.Get("Brand.Gateway.AddTitle"),
                Owner = Window.GetWindow(this)
            };

            if (dialog.ShowDialog() == true)
            {
                var config = dialog.Result;
                _gatewayManager.RegisterGateway(config);
                LoadGateways();
            }
        }

        /// <summary>连接全部网关</summary>
        private async void BtnConnectAll_Click(object sender, RoutedEventArgs e)
        {
            btnConnectAll.IsEnabled = false;
            try
            {
                await _gatewayManager.ConnectAllAsync();
            }
            finally
            {
                btnConnectAll.IsEnabled = true;
                LoadGateways();
            }
        }

        /// <summary>断开全部网关</summary>
        private async void BtnDisconnectAll_Click(object sender, RoutedEventArgs e)
        {
            btnDisconnectAll.IsEnabled = false;
            try
            {
                await _gatewayManager.DisconnectAllAsync();
            }
            finally
            {
                btnDisconnectAll.IsEnabled = true;
                LoadGateways();
            }
        }

        /// <summary>刷新</summary>
        private void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            LoadGateways();
        }

        // ===================== 卡片事件路由 ====================

        private async void OnCardConnectRequested(string gatewayId)
        {
            var gw = _gatewayManager.GetGateway(gatewayId);
            if (gw != null)
                await gw.ConnectAsync();
            UpdateStatusBar();
        }

        private async void OnCardDisconnectRequested(string gatewayId)
        {
            var gw = _gatewayManager.GetGateway(gatewayId);
            if (gw != null)
                await gw.DisconnectAsync();
            UpdateStatusBar();
        }

        private void OnCardEditRequested(string gatewayId)
        {
            var gw = _gateways.FirstOrDefault(g => g.Id == gatewayId);
            if (gw == null || gw.Config == null) return;

            var dialog = new GatewayEditDialog(gw.Config)
            {
                Title = Loc.Get("Brand.Gateway.EditTitle"),
                Owner = Window.GetWindow(this)
            };

            if (dialog.ShowDialog() == true)
            {
                // GatewayManager 不支持直接更新，先注销再重新注册
                _gatewayManager.UnregisterGateway(gatewayId);
                _gatewayManager.RegisterGateway(dialog.Result);
                LoadGateways();
            }
        }

        private void OnCardDeleteRequested(string gatewayId)
        {
            var result = MessageBox.Show(
                Loc.Get("Brand.Gateway.ConfirmDelete"),
                Loc.Get("Brand.Gateway.DeleteTitle"),
                MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                _gatewayManager.UnregisterGateway(gatewayId);
                LoadGateways();
            }
        }

        // ===================== 实时状态更新 ====================

        /// <summary>网关状态变化回调（非 UI 线程）</summary>
        private void OnGatewayStateChanged(object? sender, GatewayStateEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                foreach (var child in gatewayCardsPanel.Children)
                {
                    if (child is GatewayCard card && card.GatewayId == e.GatewayId)
                    {
                        card.Status = e.NewStatus.ToString();
                    }
                }
                UpdateStatusBar();
            }));
        }

        // ===================== IRefreshable ====================

        public void RefreshLanguage()
        {
            RenderGatewayCards();
            UpdateStatusBar();
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // 网关编辑对话框（简化实现）
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// 网关编辑对话框 — 添加/编辑网关配置。
    /// </summary>
    public class GatewayEditDialog : Window
    {
        private readonly TextBox _txtName = new();
        private readonly TextBox _txtIp = new();
        private readonly TextBox _txtPort = new();
        private readonly ComboBox _cmbMode = new();
        private readonly CheckBox _chkEnabled = new();

        /// <summary>对话框结果（网关配置）</summary>
        public GatewayConfig Result { get; private set; }

        /// <summary>从现有配置创建编辑对话框</summary>
        public GatewayEditDialog(GatewayConfig? existing = null)
        {
            Title = "Gateway";
            Width = 400;
            Height = 280;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x1a, 0x1a, 0x2e));

            Result = existing != null ? CloneConfig(existing) : new GatewayConfig();

            var panel = new StackPanel { Margin = new Thickness(16) };

            AddField(panel, "Name:", _txtName, Result.Name);
            AddField(panel, "IP:", _txtIp, Result.IpAddress);
            AddField(panel, "Port:", _txtPort, Result.Port.ToString());

            _cmbMode.Items.Add("Tunneling");
            _cmbMode.Items.Add("Routing");
            _cmbMode.SelectedIndex = Result.ConnectionMode == GatewayConnectionMode.Routing ? 1 : 0;
            AddField(panel, "Mode:", _cmbMode, null);

            _chkEnabled.Content = "Enabled";
            _chkEnabled.IsChecked = Result.Enabled;
            _chkEnabled.Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0xaa, 0xaa, 0xcc));
            panel.Children.Add(_chkEnabled);

            var btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 16, 0, 0)
            };

            var btnOk = new Button
            {
                Content = "OK",
                Width = 80,
                Margin = new Thickness(0, 0, 8, 0),
                Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(0x00, 0xcc, 0x66))
            };
            btnOk.Click += (s, e) =>
            {
                Result.Name = _txtName.Text;
                Result.IpAddress = _txtIp.Text;
                if (int.TryParse(_txtPort.Text, out int port))
                    Result.Port = port;
                Result.ConnectionMode = _cmbMode.SelectedIndex == 1
                    ? GatewayConnectionMode.Routing
                    : GatewayConnectionMode.Tunneling;
                Result.Enabled = _chkEnabled.IsChecked ?? true;
                DialogResult = true;
            };

            var btnCancel = new Button
            {
                Content = "Cancel",
                Width = 80,
                Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(0x33, 0x33, 0x55))
            };
            btnCancel.Click += (s, e) => { DialogResult = false; };

            btnPanel.Children.Add(btnOk);
            btnPanel.Children.Add(btnCancel);
            panel.Children.Add(btnPanel);

            Content = panel;
        }

        private void AddField(StackPanel panel, string label, FrameworkElement input, string? value)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
            var lbl = new TextBlock
            {
                Text = label,
                Width = 60,
                Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(0xaa, 0xaa, 0xcc)),
                VerticalAlignment = VerticalAlignment.Center
            };
            input.Width = 250;
            if (input is TextBox tb && value != null)
                tb.Text = value;
            row.Children.Add(lbl);
            row.Children.Add(input);
            panel.Children.Add(row);
        }

        private static GatewayConfig CloneConfig(GatewayConfig src)
        {
            return new GatewayConfig
            {
                Id = src.Id,
                Name = src.Name,
                IpAddress = src.IpAddress,
                Port = src.Port,
                ConnectionMode = src.ConnectionMode,
                LocalIp = src.LocalIp,
                Enabled = src.Enabled,
                HeartbeatIntervalSec = src.HeartbeatIntervalSec,
                ReconnectIntervalSec = src.ReconnectIntervalSec,
                LoadBalanceStrategy = src.LoadBalanceStrategy,
                SortOrder = src.SortOrder,
                CreatedAt = src.CreatedAt
            };
        }
    }
}
