using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger.Views.Settings
{
    /// <summary>
    /// 房间管理 UserControl —— Area + Floor 双下拉筛选 + DataGrid + CRUD。
    /// </summary>
    public partial class RoomSettingsPage : UserControl
    {
        private readonly SpaceService _space;
        private readonly ObservableCollection<RoomDisplay> _rooms = new ObservableCollection<RoomDisplay>();
        private readonly ObservableCollection<Area> _areasForFilter = new ObservableCollection<Area>();
        private readonly ObservableCollection<Floor> _floorsForFilter = new ObservableCollection<Floor>();

        public RoomSettingsPage(SpaceService spaceService)
        {
            _space = spaceService ?? new SpaceService();
            InitializeComponent();

            dgRooms.ItemsSource = _rooms;
            cmbAreaFilter.ItemsSource = _areasForFilter;
            cmbFloorFilter.ItemsSource = _floorsForFilter;

            ReloadAreas();
            ReloadFloorsCombo();
            ReloadRooms();

            _space.SpacesChanged += OnSpacesChanged;
            Unloaded += (s, e) => _space.SpacesChanged -= OnSpacesChanged;
        }

        private void OnSpacesChanged()
        {
            Dispatcher.Invoke(() =>
            {
                string currentArea = cmbAreaFilter.SelectedValue as string;
                string currentFloor = cmbFloorFilter.SelectedValue as string;
                ReloadAreas();
                if (!string.IsNullOrEmpty(currentArea) && _areasForFilter.Any(a => a.Id == currentArea))
                    cmbAreaFilter.SelectedValue = currentArea;
                ReloadFloorsCombo();
                if (!string.IsNullOrEmpty(currentFloor) && _floorsForFilter.Any(f => f.Id == currentFloor))
                    cmbFloorFilter.SelectedValue = currentFloor;
                ReloadRooms();
            });
        }

        private void ReloadAreas()
        {
            _areasForFilter.Clear();
            _areasForFilter.Add(new Area { Id = "", Name = Loc.Get("Space.AllAreas") });
            foreach (var a in _space.GetAreas()) _areasForFilter.Add(a);
            if (cmbAreaFilter.SelectedIndex < 0) cmbAreaFilter.SelectedIndex = 0;
        }

        private void ReloadFloorsCombo()
        {
            _floorsForFilter.Clear();
            _floorsForFilter.Add(new Floor { Id = "", Name = Loc.Get("Space.AllFloors") });
            string aid = cmbAreaFilter.SelectedValue as string;
            foreach (var f in _space.GetFloors(string.IsNullOrEmpty(aid) ? null : aid))
                _floorsForFilter.Add(f);
            if (cmbFloorFilter.SelectedIndex < 0) cmbFloorFilter.SelectedIndex = 0;
        }

        private void ReloadRooms()
        {
            _rooms.Clear();
            string aid = cmbAreaFilter.SelectedValue as string;
            string fid = cmbFloorFilter.SelectedValue as string;

            var rooms = _space.GetRooms(
                string.IsNullOrEmpty(fid) ? null : fid,
                string.IsNullOrEmpty(aid) ? null : aid);

            var areaMap = _space.GetAreas().ToDictionary(a => a.Id, a => a.Name);
            var floorMap = _space.GetFloors().ToDictionary(f => f.Id, f => f.Name);

            foreach (var r in rooms)
            {
                string areaName = areaMap.TryGetValue(r.AreaId ?? "", out var an) ? an : "";
                string floorName = !string.IsNullOrEmpty(r.FloorId) && floorMap.TryGetValue(r.FloorId, out var fn)
                    ? fn
                    : Loc.Get("Space.FloorNone");
                _rooms.Add(new RoomDisplay(r, areaName, floorName));
            }
        }

        private void CmbAreaFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ReloadFloorsCombo();
            ReloadRooms();
        }

        private void CmbFloorFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ReloadRooms();
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            var areas = _space.GetAreas().ToList();
            if (areas.Count == 0)
            {
                MessageBox.Show(Loc.Get("Space.MustSelectArea"));
                return;
            }
            var newRoom = new Room
            {
                AreaId = (cmbAreaFilter.SelectedValue as string) is string aid && !string.IsNullOrEmpty(aid)
                    ? aid
                    : areas[0].Id,
                FloorId = (cmbFloorFilter.SelectedValue as string) is string fid && !string.IsNullOrEmpty(fid)
                    ? fid
                    : null,
                Name = "新房间",
                OrderIndex = _rooms.Count
            };
            var dlg = new SpaceEditDialog(SpaceEditDialog.Mode.Room, newRoom, _space)
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() == true)
            {
                _space.AddRoom(newRoom);
            }
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            if (dgRooms.SelectedItem is not RoomDisplay disp)
            {
                MessageBox.Show(Loc.Get("Space.SelectRowFirst"));
                return;
            }
            var r = disp.Room;
            var copy = new Room
            {
                Id = r.Id,
                AreaId = r.AreaId,
                FloorId = r.FloorId,
                Name = r.Name,
                Code = r.Code,
                AreaM2 = r.AreaM2,
                Description = r.Description,
                OrderIndex = r.OrderIndex
            };
            var dlg = new SpaceEditDialog(SpaceEditDialog.Mode.Room, copy, _space)
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() == true)
            {
                _space.UpdateRoom(copy);
            }
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (dgRooms.SelectedItem is not RoomDisplay disp)
            {
                MessageBox.Show(Loc.Get("Space.SelectRowFirst"));
                return;
            }
            var confirm = MessageBox.Show(Loc.Get("Space.ConfirmDeleteRoom"),
                Loc.Get("Space.RoomTitle"),
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            _space.DeleteRoom(disp.Room.Id);
        }
    }

    /// <summary>DataGrid 显示用行对象</summary>
    public class RoomDisplay
    {
        public Room Room { get; }
        public string Name => Room.Name;
        public string Code => Room.Code;
        public string AreaName { get; }
        public string FloorName { get; }
        public double AreaM2 => Room.AreaM2;
        public int OrderIndex => Room.OrderIndex;

        public RoomDisplay(Room room, string areaName, string floorName)
        {
            Room = room;
            AreaName = areaName ?? string.Empty;
            FloorName = floorName ?? string.Empty;
        }
    }
}
