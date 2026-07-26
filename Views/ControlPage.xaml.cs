using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Knx.Falcon;
using KnxDebugger.Models;
using KnxDebugger.Services;
using KnxDebugger.ViewModels;
using KnxDebugger.Views.Controls;
using KnxDebugger.Views.Settings;

namespace KnxDebugger.Views
{
    /// <summary>
    /// 控制页面 —— 左侧空间树（Area → Floor → Room）+ 右侧组态画布。
    /// 通过 <see cref="ControlPageViewModel"/> 聚合树导航 / 画布 / 页面管理 / 权限模式。
    /// 鼠标缩放 / 平移在 code-behind 实现（以光标为锚点的缩放手势 + 平移拖拽）；
    /// 设计模式下控件拖拽由 <see cref="DeviceWidget"/> 自己处理。
    /// 订阅 <see cref="KnxService"/> 连接与报文事件，报文经 VM.HandleGroupMessage 路由到对应控件。
    /// </summary>
    public partial class ControlPage : UserControl, IRefreshable
    {
        private readonly KnxService _knx;
        private readonly DevicePointService _devicePoints;
        private readonly ControlPageViewModel _vm;

        // 画布平移状态（屏幕像素增量）
        private bool _panning;
        private bool _panMoved;
        private Point _panStart;

        /// <summary>构造：注入 KnxService 与 DevicePointService，建立 VM 与事件路由。</summary>
        public ControlPage(KnxService knx, DevicePointService devicePoints)
        {
            _knx = knx;
            _devicePoints = devicePoints;
            _vm = new ControlPageViewModel(knx, devicePoints);

            InitializeComponent();
            DataContext = _vm;

            _knx.ConnectionStateChanged += OnConnectionStateChanged;
            _knx.GroupMessageReceived += OnGroupMessageReceived;
            _vm.SpaceEditRequested += OnSpaceEditRequested;
            canvasBorder.SizeChanged += CanvasBorder_SizeChanged;
        }

        // ===================== 树选择 =====================

        /// <summary>TreeView 选中变化 → 驱动 VM 加载对应 Room 的组态。</summary>
        private void TreeView_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (treeView.SelectedItem is SpaceNodeViewModel node)
            {
                _vm.SelectedNode = node;
            }
        }

        // ===================== 画布缩放 / 平移 =====================

        /// <summary>滚轮缩放：以光标逻辑坐标为锚点，保持该点屏幕位置不变。</summary>
        private void CanvasBorder_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            // canvasBorder 无自身变换，其坐标系即变换前父空间；逻辑坐标 = (屏幕 - 平移) / 缩放
            Point p = e.GetPosition(canvasBorder);
            double logicalX = (p.X - _vm.Canvas.OffsetX) / _vm.Canvas.Scale;
            double logicalY = (p.Y - _vm.Canvas.OffsetY) / _vm.Canvas.Scale;
            double factor = e.Delta > 0 ? 1.1 : 1.0 / 1.1;
            _vm.Canvas.ZoomTo(logicalX, logicalY, factor);
            UpdateViewCenter();
            e.Handled = true;
        }

        private void CanvasBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _panning = true;
            _panMoved = false;
            _panStart = e.GetPosition(canvasBorder);
            canvasBorder.CaptureMouse();
            e.Handled = true;
        }

        private void CanvasBorder_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_panning) return;
            _panning = false;
            canvasBorder.ReleaseMouseCapture();
            if (!_panMoved)
            {
                // 点击空白区域：取消选中控件
                _vm.Canvas.SelectWidget(null);
            }
            e.Handled = true;
        }

        private void CanvasBorder_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_panning) return;
            Point p = e.GetPosition(canvasBorder);
            double dx = p.X - _panStart.X;
            double dy = p.Y - _panStart.Y;
            if (Math.Abs(dx) > 2 || Math.Abs(dy) > 2) _panMoved = true;
            _vm.Canvas.Pan(dx, dy);
            UpdateViewCenter();
            _panStart = p;
        }

        /// <summary>视口尺寸变化 → 刷新可视区中心到 VM（工具栏缩放以此为锚点）。</summary>
        private void CanvasBorder_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateViewCenter();
        }

        /// <summary>
        /// 把当前可视区中心（画布视口中心）换算为逻辑坐标并写回 VM。
        /// 逻辑坐标 = (视口中心屏幕坐标 - 平移) / 缩放；工具栏放大/缩小按钮据此以可视区为中心缩放，
        /// 而非默认的逻辑原点 (0,0)。
        /// </summary>
        private void UpdateViewCenter()
        {
            double w = canvasBorder.ActualWidth;
            double h = canvasBorder.ActualHeight;
            if (w <= 0 || h <= 0) return;
            _vm.Canvas.ViewCenterX = (w / 2.0 - _vm.Canvas.OffsetX) / _vm.Canvas.Scale;
            _vm.Canvas.ViewCenterY = (h / 2.0 - _vm.Canvas.OffsetY) / _vm.Canvas.Scale;
        }

        // ===================== 设备添加 =====================

        /// <summary>「＋设备」：设计模式下弹 AddDeviceDialog，确认后由 VM 生成控件。</summary>
        private void BtnAddDevice_Click(object sender, RoutedEventArgs e)
        {
            if (!App.Permissions.IsDesignMode) return;
            var dlg = new AddDeviceDialog(_devicePoints)
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() == true && dlg.SelectedPoint != null)
            {
                _vm.AddDevice(dlg.SelectedPoint);
            }
        }

        /// <summary>控件选中事件（来自 DeviceWidget）→ 更新画布选中态以联动状态条。</summary>
        private void DeviceWidget_Selected(object sender, WidgetViewModel vm)
        {
            _vm.Canvas.SelectWidget(vm);
        }

        // ===================== KNX 事件 =====================

        private void OnConnectionStateChanged(string stateName, BusConnectionState state)
        {
            _vm.IsConnected = state == BusConnectionState.Connected;
        }

        private void OnGroupMessageReceived(GroupEventArgs e)
        {
            string address = e.DestinationAddress.ToString().Trim();
            string value = KnxService.FormatGroupValue(e.Value, "");
            _vm.HandleGroupMessage(address, value);
        }

        // ===================== 空间编辑（树右键 增/改） =====================

        /// <summary>
        /// 响应 VM 抛出的空间编辑请求：
        /// isAdd=true 按节点类型创建合适的子级实体（Area→Floor，Floor/Room→Room）并新增；
        /// isAdd=false 编辑现有实体（对话框就地修改 node.Model），确认后持久化。
        /// </summary>
        private void OnSpaceEditRequested(SpaceNodeViewModel node, bool isAdd)
        {
            if (node == null) return;

            if (isAdd)
            {
                switch (node.NodeType)
                {
                    case SpaceNodeType.Area:
                        var floor = new Floor { AreaId = node.Id, Name = "新楼层" };
                        if (ShowSpaceDialog(SpaceEditDialog.Mode.Floor, floor) == true)
                            App.Spaces.AddFloor(floor);
                        break;
                    case SpaceNodeType.Floor:
                        var roomF = new Room
                        {
                            AreaId = (node.Model as Floor)?.AreaId ?? string.Empty,
                            FloorId = node.Id,
                            Name = "新房间"
                        };
                        if (ShowSpaceDialog(SpaceEditDialog.Mode.Room, roomF) == true)
                            App.Spaces.AddRoom(roomF);
                        break;
                    case SpaceNodeType.Room:
                        var roomR = new Room
                        {
                            AreaId = (node.Model as Room)?.AreaId ?? string.Empty,
                            FloorId = (node.Model as Room)?.FloorId,
                            Name = "新房间"
                        };
                        if (ShowSpaceDialog(SpaceEditDialog.Mode.Room, roomR) == true)
                            App.Spaces.AddRoom(roomR);
                        break;
                }
            }
            else
            {
                var mode = node.NodeType switch
                {
                    SpaceNodeType.Area => SpaceEditDialog.Mode.Area,
                    SpaceNodeType.Floor => SpaceEditDialog.Mode.Floor,
                    _ => SpaceEditDialog.Mode.Room
                };
                if (ShowSpaceDialog(mode, node.Model) == true)
                {
                    switch (node.NodeType)
                    {
                        case SpaceNodeType.Area:
                            App.Spaces.UpdateArea((Area)node.Model);
                            break;
                        case SpaceNodeType.Floor:
                            App.Spaces.UpdateFloor((Floor)node.Model);
                            break;
                        case SpaceNodeType.Room:
                            App.Spaces.UpdateRoom((Room)node.Model);
                            break;
                    }
                }
            }
        }

        private bool? ShowSpaceDialog(SpaceEditDialog.Mode mode, object entity)
        {
            var dlg = new SpaceEditDialog(mode, entity, App.Spaces)
            {
                Owner = Window.GetWindow(this)
            };
            return dlg.ShowDialog();
        }

        // ===================== IRefreshable =====================

        /// <summary>语言切换：重建空间树（文案刷新）。</summary>
        public void RefreshLanguage()
        {
            _vm.RefreshLanguage();
        }
    }
}
