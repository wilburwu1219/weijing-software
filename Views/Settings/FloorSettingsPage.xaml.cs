using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger.Views.Settings
{
    /// <summary>
    /// 楼层管理 UserControl —— 顶部 Area 下拉筛选 + DataGrid + CRUD。
    /// </summary>
    public partial class FloorSettingsPage : UserControl
    {
        private readonly SpaceService _space;
        private readonly ObservableCollection<FloorDisplay> _floors = new ObservableCollection<FloorDisplay>();
        private readonly ObservableCollection<Area> _areasForFilter = new ObservableCollection<Area>();

        public FloorSettingsPage(SpaceService spaceService)
        {
            _space = spaceService ?? new SpaceService();
            InitializeComponent();

            dgFloors.ItemsSource = _floors;

            // "全部区域" 占位项
            cmbAreaFilter.ItemsSource = _areasForFilter;

            ReloadAreas();
            ReloadFloors();

            _space.SpacesChanged += OnSpacesChanged;
            Unloaded += (s, e) => _space.SpacesChanged -= OnSpacesChanged;
        }

        private void OnSpacesChanged()
        {
            Dispatcher.Invoke(() =>
            {
                string current = cmbAreaFilter.SelectedValue as string;
                ReloadAreas();
                if (!string.IsNullOrEmpty(current) && _areasForFilter.Any(a => a.Id == current))
                    cmbAreaFilter.SelectedValue = current;
                ReloadFloors();
            });
        }

        private void ReloadAreas()
        {
            _areasForFilter.Clear();
            // 全部区域占位
            _areasForFilter.Add(new Area { Id = "", Name = Loc.Get("Space.AllAreas") });
            foreach (var a in _space.GetAreas()) _areasForFilter.Add(a);
            if (cmbAreaFilter.SelectedIndex < 0) cmbAreaFilter.SelectedIndex = 0;
        }

        private void ReloadFloors()
        {
            _floors.Clear();
            string filter = cmbAreaFilter.SelectedValue as string;
            var floors = string.IsNullOrEmpty(filter)
                ? _space.GetFloors(null)
                : _space.GetFloors(filter);

            var areaMap = _space.GetAreas().ToDictionary(a => a.Id, a => a.Name);
            foreach (var f in floors)
            {
                _floors.Add(new FloorDisplay(f, areaMap.TryGetValue(f.AreaId, out var an) ? an : ""));
            }
        }

        private void CmbAreaFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ReloadFloors();
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            var areas = _space.GetAreas().ToList();
            if (areas.Count == 0)
            {
                MessageBox.Show(Loc.Get("Space.MustSelectArea"));
                return;
            }
            var newFloor = new Floor
            {
                AreaId = (cmbAreaFilter.SelectedValue as string) is string aid && !string.IsNullOrEmpty(aid)
                    ? aid
                    : areas[0].Id,
                Name = "新楼层",
                LevelIndex = _floors.Count + 1,
                OrderIndex = _floors.Count
            };
            var dlg = new SpaceEditDialog(SpaceEditDialog.Mode.Floor, newFloor, _space)
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() == true)
            {
                _space.AddFloor(newFloor);
            }
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            if (dgFloors.SelectedItem is not FloorDisplay disp)
            {
                MessageBox.Show(Loc.Get("Space.SelectRowFirst"));
                return;
            }
            var f = disp.Floor;
            var copy = new Floor
            {
                Id = f.Id,
                AreaId = f.AreaId,
                Name = f.Name,
                LevelIndex = f.LevelIndex,
                OrderIndex = f.OrderIndex
            };
            var dlg = new SpaceEditDialog(SpaceEditDialog.Mode.Floor, copy, _space)
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() == true)
            {
                _space.UpdateFloor(copy);
            }
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (dgFloors.SelectedItem is not FloorDisplay disp)
            {
                MessageBox.Show(Loc.Get("Space.SelectRowFirst"));
                return;
            }
            var confirm = MessageBox.Show(Loc.Get("Space.ConfirmDeleteFloor"),
                Loc.Get("Space.FloorTitle"),
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            _space.DeleteFloor(disp.Floor.Id);
        }
    }

    /// <summary>DataGrid 显示用行对象 —— 挂了区域名的 Floor 视图。</summary>
    public class FloorDisplay
    {
        public Floor Floor { get; }
        public string Name => Floor.Name;
        public int LevelIndex => Floor.LevelIndex;
        public int OrderIndex => Floor.OrderIndex;
        public string AreaName { get; }

        public FloorDisplay(Floor floor, string areaName)
        {
            Floor = floor;
            AreaName = areaName ?? string.Empty;
        }
    }
}
