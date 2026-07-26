using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger.Views
{
    public partial class ConnectionPage : UserControl, IRefreshable
    {
        private readonly KnxService _knx;
        private readonly LogService _logger;
        private List<Knx.Falcon.Discovery.UsbDeviceDiscoveryResult> _usbDevices = new();

        /// <summary>IP 隧道 IP（供 MainWindow 读写设置）</summary>
        public string TunnelIp
        {
            get => txtTunnelIp.Text;
            set => txtTunnelIp.Text = value;
        }
        /// <summary>IP 隧道端口</summary>
        public string TunnelPort
        {
            get => txtTunnelPort.Text;
            set => txtTunnelPort.Text = value;
        }
        /// <summary>IP 路由本机 IP</summary>
        public string RouteLocalIp
        {
            get => txtRouteLocal.Text;
            set => txtRouteLocal.Text = value;
        }

        public ConnectionPage(KnxService knx, LogService logger)
        {
            _knx = knx;
            _logger = logger;

            InitializeComponent();

            _knx.ConnectionStateChanged += OnConnectionStateChanged;
        }

        private async void BtnConnectTunnel_Click(object sender, RoutedEventArgs e)
        {
            string ip = txtTunnelIp.Text.Trim();
            if (!int.TryParse(txtTunnelPort.Text.Trim(), out int port)) port = 3671;
            await _knx.ConnectIpTunneling(ip, port);
        }

        private async void BtnConnectRoute_Click(object sender, RoutedEventArgs e)
        {
            string localIp = txtRouteLocal.Text.Trim();
            await _knx.ConnectIpRouting(string.IsNullOrEmpty(localIp) ? null : localIp);
        }

        private async void BtnConnectUsb_Click(object sender, RoutedEventArgs e)
        {
            int idx = cmbUsbDevice.SelectedIndex;
            if (idx < 0 || idx >= _usbDevices.Count)
            {
                _logger.Log(LogCategory.System, LogLevel.Warning, Loc.Get("Log.Warn.SelectUsb"));
                return;
            }
            await _knx.ConnectUsb(_usbDevices[idx]);
        }

        private void BtnRefreshUsb_Click(object sender, RoutedEventArgs e)
        {
            _usbDevices = _knx.GetUsbDevices();
            cmbUsbDevice.Items.Clear();
            foreach (var dev in _usbDevices)
            {
                cmbUsbDevice.Items.Add(string.IsNullOrEmpty(dev.DisplayName)
                    ? Loc.Get("Device.UnknownUsb") : dev.DisplayName);
            }
            if (cmbUsbDevice.Items.Count > 0)
                cmbUsbDevice.SelectedIndex = 0;
        }

        private async void BtnDisconnect_Click(object sender, RoutedEventArgs e)
        {
            await _knx.Disconnect();
        }

        private void OnConnectionStateChanged(string stateName, Knx.Falcon.BusConnectionState state)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                bool connected = state == Knx.Falcon.BusConnectionState.Connected;
                btnConnectTunnel.IsEnabled = !connected;
                btnConnectRoute.IsEnabled = !connected;
                btnConnectUsb.IsEnabled = !connected;
                btnDisconnect.IsEnabled = connected;
            }));
        }

        public void RefreshLanguage() { }
    }
}
