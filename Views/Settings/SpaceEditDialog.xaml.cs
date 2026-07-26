using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger.Views.Settings
{
    /// <summary>
    /// 通用空间实体编辑对话框 —— 支持 Area / Floor / Room 三种模式，共用一份 XAML。
    /// 调用方创建一份 Area/Floor/Room 副本，弹框保存 = 该对象已被就地修改并 DialogResult=true。
    /// </summary>
    public partial class SpaceEditDialog : Window
    {
        public enum Mode { Area, Floor, Room }

        private readonly Mode _mode;
        private readonly Area _area;
        private readonly Floor _floor;
        private readonly Room _room;
        private readonly SpaceService _space;

        private readonly ObservableCollection<Area> _areaOptions = new ObservableCollection<Area>();
        private readonly ObservableCollection<Floor> _floorOptions = new ObservableCollection<Floor>();

        public SpaceEditDialog(Mode mode, object entity, SpaceService space)
        {
            _mode = mode;
            _space = space ?? new SpaceService();
            _area = entity as Area;
            _floor = entity as Floor;
            _room = entity as Room;

            InitializeComponent();

            Loaded += (s, e) => Init();
        }

        private void Init()
        {
            switch (_mode)
            {
                case Mode.Area:
                    txtTitle.Text = Loc.Get("Space.AreaTitle");
                    pnlCode.Visibility = Visibility.Visible;
                    pnlDesc.Visibility = Visibility.Visible;

                    txtName.Text = _area.Name;
                    txtCode.Text = _area.Code;
                    txtOrder.Text = _area.OrderIndex.ToString();
                    txtDesc.Text = _area.Description;
                    break;

                case Mode.Floor:
                    txtTitle.Text = Loc.Get("Space.FloorTitle");
                    pnlAreaPicker.Visibility = Visibility.Visible;
                    pnlLevel.Visibility = Visibility.Visible;
                    pnlCode.Visibility = Visibility.Collapsed;
                    pnlDesc.Visibility = Visibility.Collapsed;

                    LoadAreaOptions();
                    cmbAreaPicker.ItemsSource = _areaOptions;
                    cmbAreaPicker.SelectedValue = _floor.AreaId;

                    txtName.Text = _floor.Name;
                    txtLevel.Text = _floor.LevelIndex.ToString();
                    txtOrder.Text = _floor.OrderIndex.ToString();
                    break;

                case Mode.Room:
                    txtTitle.Text = Loc.Get("Space.RoomTitle");
                    pnlAreaPicker.Visibility = Visibility.Visible;
                    pnlFloorPicker.Visibility = Visibility.Visible;
                    pnlAreaM2.Visibility = Visibility.Visible;
                    pnlCode.Visibility = Visibility.Visible;
                    pnlDesc.Visibility = Visibility.Visible;

                    LoadAreaOptions();
                    cmbAreaPicker.ItemsSource = _areaOptions;
                    cmbAreaPicker.SelectedValue = _room.AreaId;

                    // Floor 下拉根据 Area 联动
                    LoadFloorOptionsForArea(_room.AreaId);
                    cmbFloorPicker.ItemsSource = _floorOptions;
                    cmbFloorPicker.SelectedValue = _room.FloorId ?? "";

                    txtName.Text = _room.Name;
                    txtCode.Text = _room.Code;
                    txtAreaM2.Text = _room.AreaM2.ToString();
                    txtOrder.Text = _room.OrderIndex.ToString();
                    txtDesc.Text = _room.Description;
                    break;
            }
        }

        private void LoadAreaOptions()
        {
            _areaOptions.Clear();
            foreach (var a in _space.GetAreas()) _areaOptions.Add(a);
        }

        private void LoadFloorOptionsForArea(string areaId)
        {
            _floorOptions.Clear();
            _floorOptions.Add(new Floor { Id = "", Name = Loc.Get("Space.FloorNone") });
            foreach (var f in _space.GetFloors(areaId)) _floorOptions.Add(f);
        }

        private void CmbAreaPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_mode != Mode.Room) return;
            string aid = cmbAreaPicker.SelectedValue as string;
            LoadFloorOptionsForArea(aid);
            cmbFloorPicker.SelectedIndex = 0;
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            int orderIdx = 0;
            int.TryParse(txtOrder.Text, out orderIdx);

            switch (_mode)
            {
                case Mode.Area:
                    if (string.IsNullOrWhiteSpace(txtName.Text))
                    {
                        MessageBox.Show(Loc.Get("Space.ColName"));
                        return;
                    }
                    _area.Name = txtName.Text.Trim();
                    _area.Code = txtCode.Text?.Trim() ?? string.Empty;
                    _area.Description = txtDesc.Text ?? string.Empty;
                    _area.OrderIndex = orderIdx;
                    break;

                case Mode.Floor:
                    string aid = cmbAreaPicker.SelectedValue as string;
                    if (string.IsNullOrEmpty(aid))
                    {
                        MessageBox.Show(Loc.Get("Space.MustSelectArea"));
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(txtName.Text))
                    {
                        MessageBox.Show(Loc.Get("Space.ColName"));
                        return;
                    }
                    int level = 0;
                    int.TryParse(txtLevel.Text, out level);
                    _floor.AreaId = aid;
                    _floor.Name = txtName.Text.Trim();
                    _floor.LevelIndex = level;
                    _floor.OrderIndex = orderIdx;
                    break;

                case Mode.Room:
                    string aid2 = cmbAreaPicker.SelectedValue as string;
                    if (string.IsNullOrEmpty(aid2))
                    {
                        MessageBox.Show(Loc.Get("Space.MustSelectArea"));
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(txtName.Text))
                    {
                        MessageBox.Show(Loc.Get("Space.ColName"));
                        return;
                    }
                    string fid = cmbFloorPicker.SelectedValue as string;
                    double m2 = 0;
                    double.TryParse(txtAreaM2.Text, out m2);
                    _room.AreaId = aid2;
                    _room.FloorId = string.IsNullOrEmpty(fid) ? null : fid;
                    _room.Name = txtName.Text.Trim();
                    _room.Code = txtCode.Text?.Trim() ?? string.Empty;
                    _room.AreaM2 = m2;
                    _room.OrderIndex = orderIdx;
                    _room.Description = txtDesc.Text ?? string.Empty;
                    break;
            }

            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
