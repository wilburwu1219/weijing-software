using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger.Views
{
    public partial class ScanPage : UserControl, IRefreshable
    {
        private readonly KnxService _knx;
        private readonly LogService _logger;
        private readonly ObservableCollection<DeviceInfo> _devices = new();

        private static readonly string[] _colKeys =
        {
            "Col.Name", "Col.Address", "Col.MacOrSerial", "Col.Medium", "Col.Details"
        };

        public ScanPage(KnxService knx, LogService logger)
        {
            _knx = knx;
            _logger = logger;

            InitializeComponent();
            dgDevices.ItemsSource = _devices;
            RefreshColumnHeaders();
        }

        private async void BtnScanIp_Click(object sender, RoutedEventArgs e)
        {
            btnScanIp.IsEnabled = false;
            try
            {
                _devices.Clear();
                var results = await _knx.DiscoverIpDevices();
                foreach (var dev in results)
                {
                    _devices.Add(new DeviceInfo
                    {
                        Name = dev.FriendlyName ?? Loc.Get("Device.Unknown"),
                        Address = dev.IndividualAddress.ToString(),
                        MacOrSerial = dev.MacAddress?.ToString() ?? "",
                        Medium = "IP",
                        Details = dev.MacAddress?.ToString() ?? "",
                        Source = dev
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.Log(LogCategory.System, LogLevel.Error, ex.Message);
            }
            finally
            {
                btnScanIp.IsEnabled = true;
            }
        }

        private void BtnScanUsb_Click(object sender, RoutedEventArgs e)
        {
            _devices.Clear();
            var results = _knx.GetUsbDevices();
            foreach (var dev in results)
            {
                _devices.Add(new DeviceInfo
                {
                    Name = dev.DisplayName ?? Loc.Get("Device.UnknownUsb"),
                    Address = "",
                    MacOrSerial = "",
                    Medium = "USB",
                    Details = "",
                    UsbDevice = dev
                });
            }
        }

        private async void DgDevices_DoubleClick(object sender, RoutedEventArgs e)
        {
            if (dgDevices.SelectedItem is not DeviceInfo info) return;

            if (info.UsbDevice != null)
            {
                await _knx.ConnectUsb(info.UsbDevice);
            }
        }

        public void RefreshLanguage()
        {
            RefreshColumnHeaders();
        }

        private void RefreshColumnHeaders()
        {
            if (dgDevices.Columns.Count == 0) return;
            for (int i = 0; i < dgDevices.Columns.Count && i < _colKeys.Length; i++)
                dgDevices.Columns[i].Header = Loc.Get(_colKeys[i]);
        }
    }

    public class DeviceInfo
    {
        public string Name { get; set; } = "";
        public string Address { get; set; } = "";
        public string MacOrSerial { get; set; } = "";
        public string Medium { get; set; } = "";
        public string Details { get; set; } = "";
        public object Source { get; set; }
        public Knx.Falcon.Discovery.UsbDeviceDiscoveryResult UsbDevice { get; set; }
    }
}
