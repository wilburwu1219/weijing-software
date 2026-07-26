using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;
using KnxDebugger.ViewModels;
using KnxDebugger.Views.Settings;

namespace KnxDebugger.Views.Controls
{
    /// <summary>
    /// 页面管理弹窗内容 —— 区域 / 楼层 / 房间 三区块 CRUD，
    /// 按钮打开 <see cref="SpaceEditDialog"/>，确认后调用 <see cref="PageManageViewModel"/> 命令（内部走 SpaceService）。
    /// 任意变更触发 SpaceService.SpacesChanged → 控制页左树即时重建。
    /// </summary>
    public partial class PageManagePanel : UserControl
    {
        private PageManageViewModel VM => DataContext as PageManageViewModel;

        public PageManagePanel()
        {
            InitializeComponent();
        }

        private SpaceEditDialog CreateDialog(SpaceEditDialog.Mode mode, object entity)
        {
            return new SpaceEditDialog(mode, entity, App.Spaces)
            {
                Owner = Window.GetWindow(this)
            };
        }

        // ===================== 区域 =====================

        private void BtnAddArea_Click(object sender, RoutedEventArgs e)
        {
            var a = new Area();
            var dlg = CreateDialog(SpaceEditDialog.Mode.Area, a);
            if (dlg.ShowDialog() == true) VM?.AddAreaCommand.Execute(a);
        }

        private void BtnEditArea_Click(object sender, RoutedEventArgs e)
        {
            if (VM?.SelectedArea == null) return;
            var a = VM.SelectedArea;
            var dlg = CreateDialog(SpaceEditDialog.Mode.Area, a);
            if (dlg.ShowDialog() == true) VM.EditAreaCommand.Execute(a);
        }

        private void BtnDelArea_Click(object sender, RoutedEventArgs e)
        {
            if (VM?.SelectedArea != null) VM.DeleteAreaCommand.Execute(VM.SelectedArea);
        }

        private void BtnCopyArea_Click(object sender, RoutedEventArgs e)
        {
            if (VM?.SelectedArea != null) VM.CopyAreaCommand.Execute(VM.SelectedArea);
        }

        // ===================== 楼层 =====================

        private void BtnAddFloor_Click(object sender, RoutedEventArgs e)
        {
            var f = new Floor
            {
                AreaId = VM?.SelectedArea?.Id ?? VM?.Areas.FirstOrDefault()?.Id ?? string.Empty
            };
            var dlg = CreateDialog(SpaceEditDialog.Mode.Floor, f);
            if (dlg.ShowDialog() == true) VM?.AddFloorCommand.Execute(f);
        }

        private void BtnEditFloor_Click(object sender, RoutedEventArgs e)
        {
            if (VM?.SelectedFloor == null) return;
            var f = VM.SelectedFloor;
            var dlg = CreateDialog(SpaceEditDialog.Mode.Floor, f);
            if (dlg.ShowDialog() == true) VM.EditFloorCommand.Execute(f);
        }

        private void BtnDelFloor_Click(object sender, RoutedEventArgs e)
        {
            if (VM?.SelectedFloor != null) VM.DeleteFloorCommand.Execute(VM.SelectedFloor);
        }

        private void BtnCopyFloor_Click(object sender, RoutedEventArgs e)
        {
            if (VM?.SelectedFloor != null) VM.CopyFloorCommand.Execute(VM.SelectedFloor);
        }

        // ===================== 房间 =====================

        private void BtnAddRoom_Click(object sender, RoutedEventArgs e)
        {
            var r = new Room();
            if (VM?.SelectedFloor != null)
            {
                r.AreaId = VM.SelectedFloor.AreaId;
                r.FloorId = VM.SelectedFloor.Id;
            }
            else if (VM?.SelectedArea != null)
            {
                r.AreaId = VM.SelectedArea.Id;
            }
            var dlg = CreateDialog(SpaceEditDialog.Mode.Room, r);
            if (dlg.ShowDialog() == true) VM?.AddRoomCommand.Execute(r);
        }

        private void BtnEditRoom_Click(object sender, RoutedEventArgs e)
        {
            if (VM?.SelectedRoom == null) return;
            var r = VM.SelectedRoom;
            var dlg = CreateDialog(SpaceEditDialog.Mode.Room, r);
            if (dlg.ShowDialog() == true) VM.EditRoomCommand.Execute(r);
        }

        private void BtnDelRoom_Click(object sender, RoutedEventArgs e)
        {
            if (VM?.SelectedRoom != null) VM.DeleteRoomCommand.Execute(VM.SelectedRoom);
        }

        private void BtnCopyRoom_Click(object sender, RoutedEventArgs e)
        {
            if (VM?.SelectedRoom != null) VM.CopyRoomCommand.Execute(VM.SelectedRoom);
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            if (VM != null) VM.IsOpen = false;
        }
    }
}
