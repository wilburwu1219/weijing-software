using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;

using DeviceType = WeijingControl.Core.Models.DeviceType;
namespace KnxDebugger.Views.Controls
{
    /// <summary>
    /// 添加设备控件对话框 —— 从已启用的 DevicePoint 列表中选择一个，
    /// 确认后由调用方（ControlPage）按其 DeviceType 生成 WidgetViewModel。
    /// </summary>
    public partial class AddDeviceDialog : Window
    {
        private readonly ObservableCollection<DevicePoint> _all = new ObservableCollection<DevicePoint>();
        private readonly ObservableCollection<DevicePoint> _filtered = new ObservableCollection<DevicePoint>();

        /// <summary>选中的设备点位（确认后有效）</summary>
        public DevicePoint SelectedPoint { get; private set; }

        /// <summary>构造：传入全局 DevicePointService 实例以列出可添加点位。</summary>
        public AddDeviceDialog(DevicePointService svc)
        {
            InitializeComponent();

            if (svc != null)
            {
                foreach (var p in svc.Points.Where(p => p.Enabled))
                    _all.Add(p);
            }

            lstPoints.ItemsSource = _filtered;
            ApplyFilter(string.Empty);
        }

        private void ApplyFilter(string text)
        {
            _filtered.Clear();
            var q = _all.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(text))
            {
                string t = text.Trim().ToLowerInvariant();
                q = q.Where(p =>
                    (p.Name ?? string.Empty).ToLowerInvariant().Contains(t) ||
                    (p.ControlAddress ?? string.Empty).ToLowerInvariant().Contains(t));
            }
            foreach (var p in q) _filtered.Add(p);
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilter(txtSearch.Text ?? string.Empty);
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            if (lstPoints.SelectedItem is DevicePoint p)
            {
                SelectedPoint = p;
                DialogResult = true;
                Close();
            }
            else
            {
                MessageBox.Show("请先选择一个设备点位。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
