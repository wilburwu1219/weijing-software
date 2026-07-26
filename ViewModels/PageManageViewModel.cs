using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger.ViewModels
{
    /// <summary>
    /// 页面管理弹窗 ViewModel —— 维护 区域 / 楼层 / 房间 三类集合，
    /// 提供 增 / 改 / 复制 / 删 命令（直接调用 <see cref="SpaceService"/>）。
    /// 任何变更后调用 <see cref="RefreshFromSpaceService"/>，并依赖 <see cref="SpaceService.SpacesChanged"/>
    /// 让控制页左树即时重建。
    /// </summary>
    public partial class PageManageViewModel : ObservableObject
    {
        /// <summary>区域集合</summary>
        [ObservableProperty]
        private ObservableCollection<Area> _areas = new ObservableCollection<Area>();

        /// <summary>楼层集合</summary>
        [ObservableProperty]
        private ObservableCollection<Floor> _floors = new ObservableCollection<Floor>();

        /// <summary>房间集合</summary>
        [ObservableProperty]
        private ObservableCollection<Room> _rooms = new ObservableCollection<Room>();

        /// <summary>当前选中区域（用于新增楼层/房间时确定上级）</summary>
        [ObservableProperty]
        private Area _selectedArea;

        /// <summary>当前选中楼层</summary>
        [ObservableProperty]
        private Floor _selectedFloor;

        /// <summary>当前选中房间</summary>
        [ObservableProperty]
        private Room _selectedRoom;

        /// <summary>弹窗是否展开</summary>
        [ObservableProperty]
        private bool _isOpen;

        public PageManageViewModel()
        {
            RefreshFromSpaceService();
        }

        /// <summary>从 <see cref="SpaceService"/> 重新拉取三类集合</summary>
        public void RefreshFromSpaceService()
        {
            Areas = new ObservableCollection<Area>(App.Spaces.GetAreas());
            Floors = new ObservableCollection<Floor>(App.Spaces.GetFloors());
            Rooms = new ObservableCollection<Room>(App.Spaces.GetRooms());
        }

        // ===================== 区域 CRUD =====================

        [RelayCommand]
        private void AddArea(Area a)
        {
            if (a == null) return;
            App.Spaces.AddArea(a);
            RefreshFromSpaceService();
        }

        [RelayCommand]
        private void EditArea(Area a)
        {
            if (a == null) return;
            App.Spaces.UpdateArea(a);
            RefreshFromSpaceService();
        }

        [RelayCommand]
        private void DeleteArea(Area a)
        {
            if (a == null) return;
            App.Spaces.DeleteArea(a.Id);
            RefreshFromSpaceService();
        }

        [RelayCommand]
        private void CopyArea(Area a)
        {
            if (a == null) return;
            App.Spaces.AddArea(new Area
            {
                Name = a.Name + "(副本)",
                Code = a.Code,
                Description = a.Description,
                OrderIndex = a.OrderIndex
            });
            RefreshFromSpaceService();
        }

        // ===================== 楼层 CRUD =====================

        [RelayCommand]
        private void AddFloor(Floor f)
        {
            if (f == null) return;
            App.Spaces.AddFloor(f);
            RefreshFromSpaceService();
        }

        [RelayCommand]
        private void EditFloor(Floor f)
        {
            if (f == null) return;
            App.Spaces.UpdateFloor(f);
            RefreshFromSpaceService();
        }

        [RelayCommand]
        private void DeleteFloor(Floor f)
        {
            if (f == null) return;
            App.Spaces.DeleteFloor(f.Id);
            RefreshFromSpaceService();
        }

        [RelayCommand]
        private void CopyFloor(Floor f)
        {
            if (f == null) return;
            App.Spaces.AddFloor(new Floor
            {
                AreaId = f.AreaId,
                Name = f.Name + "(副本)",
                LevelIndex = f.LevelIndex,
                OrderIndex = f.OrderIndex
            });
            RefreshFromSpaceService();
        }

        // ===================== 房间 CRUD =====================

        [RelayCommand]
        private void AddRoom(Room r)
        {
            if (r == null) return;
            App.Spaces.AddRoom(r);
            RefreshFromSpaceService();
        }

        [RelayCommand]
        private void EditRoom(Room r)
        {
            if (r == null) return;
            App.Spaces.UpdateRoom(r);
            RefreshFromSpaceService();
        }

        [RelayCommand]
        private void DeleteRoom(Room r)
        {
            if (r == null) return;
            App.Spaces.DeleteRoom(r.Id);
            RefreshFromSpaceService();
        }

        [RelayCommand]
        private void CopyRoom(Room r)
        {
            if (r == null) return;
            App.Spaces.AddRoom(new Room
            {
                AreaId = r.AreaId,
                FloorId = r.FloorId,
                Name = r.Name + "(副本)",
                Code = r.Code,
                AreaM2 = r.AreaM2,
                OrderIndex = r.OrderIndex
            });
            RefreshFromSpaceService();
        }
    }
}
