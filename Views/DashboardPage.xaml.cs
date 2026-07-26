using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Knx.Falcon;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger.Views
{
    /// <summary>
    /// 概况页面 — 显示设备信息、网络信息和 KNX 总线状态。
    /// 对应 DEMO 的 home.html。
    /// </summary>
    public partial class DashboardPage : UserControl, IRefreshable
    {
        private readonly KnxService _knx;
        private readonly LogService _logger;
        private readonly StatusManager _statusManager;
        private readonly DevicePointService _devicePoints;
        private readonly DispatcherTimer _refreshTimer;
        private readonly DateTime _startTime;

        public DashboardPage(KnxService knx, LogService logger, StatusManager statusManager, DevicePointService devicePoints)
        {
            _knx = knx;
            _logger = logger;
            _statusManager = statusManager;
            _devicePoints = devicePoints;
            _startTime = DateTime.Now;

            InitializeComponent();

            _knx.ConnectionStateChanged += OnConnectionStateChanged;
            _knx.CountersChanged += OnCountersChanged;

            // 每 5 秒刷新运行时长
            _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _refreshTimer.Tick += (s, e) => RefreshUptime();
            _refreshTimer.Start();

            RefreshAll();
        }

        // ===================== 数据刷新 ====================

        private void RefreshAll()
        {
            RefreshDeviceInfo();
            RefreshNetworkInfo();
            RefreshKnxStatus();
            RefreshCounters();
            RefreshUptime();
        }

        private void RefreshDeviceInfo()
        {
            // 设备编码（使用机器名 + 进程标识）
            txtDeviceCode.Text = Environment.MachineName + "-KNX";
            txtDeviceModel.Text = "KNX Smart Gateway";
            txtDeviceVersion.Text = "v1.0.0";

            // 设备状态（在线）
            dotDeviceStatus.Fill = (Brush)Application.Current.Resources["Brand.Success"];
            txtDeviceStatus.Text = Loc.Get("Dash.Online");
        }

        private void RefreshNetworkInfo()
        {
            // 获取本机 IP 地址
            string lanIp = GetLocalIpAddress();
            txtLanIp.Text = string.IsNullOrEmpty(lanIp) ? "127.0.0.1" : lanIp;

            // WAN IP（局域网内通常无法获取公网 IP，显示 LAN IP 作为替代）
            txtWanIp.Text = lanIp ?? "—";

            // 在线状态
            bool hasNetwork = NetworkInterface.GetIsNetworkAvailable();
            dotOnline.Fill = hasNetwork
                ? (Brush)Application.Current.Resources["Brand.Success"]
                : (Brush)Application.Current.Resources["Brand.Danger"];
            txtOnline.Text = hasNetwork ? Loc.Get("Dash.Online") : Loc.Get("Dash.Offline");
        }

        private void RefreshKnxStatus()
        {
            bool connected = _knx.IsConnected;
            dotKnxStatus.Fill = connected
                ? (Brush)Application.Current.Resources["Brand.Success"]
                : (Brush)Application.Current.Resources["Brand.Danger"];
            txtKnxStatus.Text = connected ? Loc.Get("Status.Connected") : Loc.Get("Status.Disconnected");
        }

        private void RefreshCounters()
        {
            // 设备统计
            if (_devicePoints != null)
            {
                txtTotalPoints.Text = _devicePoints.Points.Count.ToString();
                txtEnabledPoints.Text = _devicePoints.Points.Count(p => p.Enabled).ToString();
            }
            txtSendCount.Text = _knx.SendCount.ToString();
            txtRecvCount.Text = _knx.ReceiveCount.ToString();
        }

        private void RefreshUptime()
        {
            var elapsed = DateTime.Now - _startTime;
            txtUptime.Text = $"{(int)elapsed.TotalHours:D2}:{elapsed.Minutes:D2}:{elapsed.Seconds:D2}";
        }

        /// <summary>获取本机 IPv4 地址（非回环）</summary>
        private string GetLocalIpAddress()
        {
            try
            {
                var host = System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName());
                foreach (var addr in host.AddressList)
                {
                    if (addr.AddressFamily == AddressFamily.InterNetwork &&
                        !addr.ToString().StartsWith("169.254"))
                    {
                        return addr.ToString();
                    }
                }
            }
            catch { }
            return null;
        }

        // ===================== 事件处理 ====================

        private void OnConnectionStateChanged(string stateName, BusConnectionState state)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                RefreshKnxStatus();
            }));
        }

        private void OnCountersChanged()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                RefreshCounters();
            }));
        }

        private void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            RefreshAll();
        }

        // ===================== IRefreshable ====================

        public void RefreshLanguage()
        {
            RefreshAll();
        }
    }
}
