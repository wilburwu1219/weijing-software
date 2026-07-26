using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;
using Microsoft.Win32;

using DeviceType = WeijingControl.Core.Models.DeviceType;
namespace KnxDebugger.Views
{
    public partial class DevicePointsPage : UserControl, IRefreshable
    {
        private readonly DevicePointService _devicePoints;
        private readonly KnxService _knx;
        private readonly LogService _logger;
        private readonly ObservableCollection<DevicePoint> _filtered = new ObservableCollection<DevicePoint>();

        private string _areaFilter = string.Empty;
        private DeviceType? _typeFilter;
        private string _searchText = string.Empty;

        // DataGrid 列头 i18n keys
        private static readonly string[] _colKeys =
        {
            "DP.ColEnabled", "DP.ColName", "DP.ColType", "DP.ColControlAddr",
            "DP.ColStatusAddr", "DP.ColDpt", "DP.ColArea", "DP.ColRoom"
        };

        public DevicePointsPage(DevicePointService devicePoints, KnxService knx, LogService logger)
        {
            _devicePoints = devicePoints;
            _knx = knx;
            _logger = logger;

            InitializeComponent();

            // 填充类型下拉
            cmbFilterType.Items.Add(Loc.Get("Filter.All"));
            foreach (var dt in Enum.GetValues(typeof(DeviceType)))
                cmbFilterType.Items.Add(Loc.Get($"DevType.{dt}"));
            cmbFilterType.SelectedIndex = 0;

            // DataGrid 绑定
            dgPoints.ItemsSource = _filtered;

            // 订阅点位变化
            _devicePoints.PointsChanged += OnPointsChanged;

            RefreshAreaFilter();
            ApplyFilter();
            RefreshColumnHeaders();
        }

        // ===================== 筛选 ====================

        private void OnPointsChanged()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                RefreshAreaFilter();
                ApplyFilter();
            }));
        }

        private void RefreshAreaFilter()
        {
            string selected = cmbFilterArea.SelectedItem?.ToString() ?? Loc.Get("Filter.All");
            cmbFilterArea.Items.Clear();
            cmbFilterArea.Items.Add(Loc.Get("Filter.All"));
            foreach (var area in _devicePoints.GetAreas())
                cmbFilterArea.Items.Add(area);
            for (int i = 0; i < cmbFilterArea.Items.Count; i++)
            {
                if (cmbFilterArea.Items[i].ToString() == selected)
                {
                    cmbFilterArea.SelectedIndex = i;
                    return;
                }
            }
            cmbFilterArea.SelectedIndex = 0;
        }

        private void ApplyFilter()
        {
            _filtered.Clear();
            var points = _devicePoints.Points.AsEnumerable();

            if (!string.IsNullOrEmpty(_areaFilter))
                points = points.Where(p => p.Area == _areaFilter);

            if (_typeFilter.HasValue)
                points = points.Where(p => p.DeviceType == _typeFilter.Value);

            if (!string.IsNullOrEmpty(_searchText))
                points = points.Where(p => p.Name != null && p.Name.Contains(_searchText, StringComparison.OrdinalIgnoreCase));

            foreach (var p in points)
                _filtered.Add(p);
        }

        // ===================== 事件处理 ====================

        private void CmbFilterArea_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbFilterArea.SelectedItem == null) return;
            string sel = cmbFilterArea.SelectedItem.ToString();
            _areaFilter = sel == Loc.Get("Filter.All") ? string.Empty : sel;
            ApplyFilter();
        }

        private void CmbFilterType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbFilterType.SelectedItem == null) return;
            string sel = cmbFilterType.SelectedItem.ToString();
            if (sel == Loc.Get("Filter.All"))
            {
                _typeFilter = null;
            }
            else
            {
                foreach (var dt in Enum.GetValues(typeof(DeviceType)))
                {
                    if (Loc.Get($"DevType.{dt}") == sel)
                    {
                        _typeFilter = (DeviceType)dt;
                        break;
                    }
                }
            }
            ApplyFilter();
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            _searchText = txtSearch.Text?.Trim() ?? string.Empty;
            ApplyFilter();
        }

        // ===================== CRUD ====================

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            var point = new DevicePoint
            {
                Name = $"Device-{_devicePoints.Points.Count + 1}",
                DeviceType = DeviceType.Light,
                ControlAddress = "1/1/1",
                DptType = "DPT 1.001 (Switch)",
                Area = "",
                Room = "",
                Enabled = true
            };
            _devicePoints.Add(point);
            _devicePoints.Save();
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (dgPoints.SelectedItems.Count == 0) return;
            var toRemove = dgPoints.SelectedItems.Cast<DevicePoint>().ToList();
            foreach (var p in toRemove)
                _devicePoints.Remove(p.Id);
            _devicePoints.Save();
        }

        private void BtnImport_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = Loc.Get("Filter.Json") };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    _devicePoints.ImportJson(dlg.FileName);
                    _devicePoints.Save();
                    _logger.Log(LogCategory.System, LogLevel.Info, $"Imported device points from {dlg.FileName}");
                }
                catch (Exception ex)
                {
                    _logger.Log(LogCategory.System, LogLevel.Error, Loc.GetText("Log.Error.ImportFailed", ex.Message));
                }
            }
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = Loc.Get("Filter.Json"), FileName = "device_points.json" };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    _devicePoints.ExportJson(dlg.FileName);
                    _logger.Log(LogCategory.System, LogLevel.Info, $"Exported device points to {dlg.FileName}");
                }
                catch (Exception ex)
                {
                    _logger.Log(LogCategory.System, LogLevel.Error, ex.Message);
                }
            }
        }

        private async void BtnReadValue_Click(object sender, RoutedEventArgs e)
        {
            if (!_knx.IsConnected)
            {
                _logger.Log(LogCategory.System, LogLevel.Warning, Loc.Get("Log.Warn.ConnectFirstShort"));
                return;
            }
            var selected = dgPoints.SelectedItems.Cast<DevicePoint>().Where(p => !string.IsNullOrEmpty(p.StatusAddress));
            foreach (var p in selected)
            {
                await _knx.RequestGroupValue(p.StatusAddress);
            }
        }

        // ===================== IRefreshable ====================

        public void RefreshLanguage()
        {
            RefreshAreaFilter();
            // 重建类型下拉
            cmbFilterType.Items.Clear();
            cmbFilterType.Items.Add(Loc.Get("Filter.All"));
            foreach (var dt in Enum.GetValues(typeof(DeviceType)))
                cmbFilterType.Items.Add(Loc.Get($"DevType.{dt}"));
            cmbFilterType.SelectedIndex = 0;
            RefreshColumnHeaders();
        }

        private void RefreshColumnHeaders()
        {
            if (dgPoints.Columns.Count == 0) return;
            for (int i = 0; i < dgPoints.Columns.Count && i < _colKeys.Length; i++)
                dgPoints.Columns[i].Header = Loc.Get(_colKeys[i]);
        }
    }
}
