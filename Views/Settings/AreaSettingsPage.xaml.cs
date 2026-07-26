using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger.Views.Settings
{
    /// <summary>
    /// 区域管理 UserControl —— DataGrid + 增删改。
    /// 编辑走轻量弹窗 SpaceEditDialog.EditArea。
    /// </summary>
    public partial class AreaSettingsPage : UserControl
    {
        private readonly SpaceService _space;
        private readonly ObservableCollection<Area> _areas = new ObservableCollection<Area>();

        public AreaSettingsPage(SpaceService spaceService)
        {
            _space = spaceService ?? new SpaceService();
            InitializeComponent();

            dgAreas.ItemsSource = _areas;
            Reload();

            _space.SpacesChanged += Reload;
            Unloaded += (s, e) => _space.SpacesChanged -= Reload;
        }

        private void Reload()
        {
            Dispatcher.Invoke(() =>
            {
                _areas.Clear();
                foreach (var a in _space.GetAreas())
                    _areas.Add(a);
            });
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            var newArea = new Area
            {
                Name = "新区域",
                OrderIndex = _areas.Count
            };
            var dlg = new SpaceEditDialog(SpaceEditDialog.Mode.Area, newArea, _space)
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() == true)
            {
                _space.AddArea(newArea);
            }
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            if (dgAreas.SelectedItem is not Area selected)
            {
                MessageBox.Show(Loc.Get("Space.SelectRowFirst"));
                return;
            }
            var copy = new Area
            {
                Id = selected.Id,
                Name = selected.Name,
                Code = selected.Code,
                Description = selected.Description,
                OrderIndex = selected.OrderIndex
            };
            var dlg = new SpaceEditDialog(SpaceEditDialog.Mode.Area, copy, _space)
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() == true)
            {
                _space.UpdateArea(copy);
            }
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (dgAreas.SelectedItem is not Area selected)
            {
                MessageBox.Show(Loc.Get("Space.SelectRowFirst"));
                return;
            }
            var confirm = MessageBox.Show(Loc.Get("Space.ConfirmDeleteArea"),
                Loc.Get("Space.AreaTitle"),
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            _space.DeleteArea(selected.Id);
        }
    }
}
