using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KnxDebugger.Models;
using KnxDebugger.Services;

using DeviceType = WeijingControl.Core.Models.DeviceType;
namespace KnxDebugger.ViewModels
{
    /// <summary>
    /// 控制页根 ViewModel —— 组合树导航 / 画布 / 页面管理 / 权限模式。
    /// 从 <see cref="App.Spaces"/> 构建三级树；选中 Room 节点经
    /// <see cref="App.ControlPages"/> 加载组态到 <see cref="Canvas"/>。
    /// 订阅 <see cref="PermissionService.ModeChanged"/> / <see cref="SpaceService.SpacesChanged"/> /
    /// <see cref="ControlPageService.ConfigsChanged"/> 维护 UI 一致性。
    /// </summary>
    public partial class ControlPageViewModel : ObservableObject
    {
        private readonly KnxService _knx;
        private readonly DevicePointService _devicePoints;

        /// <summary>树节点集合（Area → Floor → Room）</summary>
        [ObservableProperty]
        private ObservableCollection<SpaceNodeViewModel> _treeNodes = new ObservableCollection<SpaceNodeViewModel>();

        /// <summary>当前选中节点</summary>
        [ObservableProperty]
        private SpaceNodeViewModel _selectedNode;

        /// <summary>画布 VM</summary>
        [ObservableProperty]
        private CanvasViewModel _canvas;

        /// <summary>页面管理 VM</summary>
        [ObservableProperty]
        private PageManageViewModel _pageManage;

        /// <summary>是否为设计模式（绑定权限服务）</summary>
        [ObservableProperty]
        private bool _isDesignMode;

        /// <summary>模式切换按钮文字</summary>
        [ObservableProperty]
        private string _modeLabel = "进入设计";

        /// <summary>是否允许切换模式（仅管理员）</summary>
        [ObservableProperty]
        private bool _canToggle;

        /// <summary>是否连接</summary>
        [ObservableProperty]
        private bool _isConnected;

        /// <summary>页面标题（当前 建筑/楼层/房间）</summary>
        [ObservableProperty]
        private string _pageTitle = "控制页面";

        /// <summary>请求编辑空间节点（由 View 弹出 SpaceEditDialog）</summary>
        public event Action<SpaceNodeViewModel, bool> SpaceEditRequested;

        /// <summary>当前页面配置（用于保存布局）</summary>
        private ControlPageConfig _currentConfig;

        public ControlPageViewModel(KnxService knx, DevicePointService devicePoints)
        {
            _knx = knx;
            _devicePoints = devicePoints;

            Canvas = new CanvasViewModel(devicePoints, knx);
            PageManage = new PageManageViewModel();

            IsDesignMode = App.Permissions.IsDesignMode;
            CanToggle = App.Permissions.CanToggle;
            ModeLabel = IsDesignMode ? "退出设计" : "进入设计";

            App.Permissions.ModeChanged += OnPermissionModeChanged;
            App.Spaces.SpacesChanged += OnSpacesChanged;
            App.ControlPages.ConfigsChanged += OnConfigsChanged;

            BuildTree();
            LoadSelectedPageCommand.Execute(null);
        }

        // ===================== 权限模式 =====================

        private void OnPermissionModeChanged()
        {
            IsDesignMode = App.Permissions.IsDesignMode;
            CanToggle = App.Permissions.CanToggle;
            ModeLabel = IsDesignMode ? "退出设计" : "进入设计";
        }

        // ===================== 空间变更 =====================

        private void OnSpacesChanged() => BuildTree();

        private void OnConfigsChanged()
        {
            if (SelectedNode != null) LoadSelectedPage(SelectedNode);
        }

        // ===================== 树构建 =====================

        private void BuildTree()
        {
            var nodes = new ObservableCollection<SpaceNodeViewModel>();
            foreach (var area in App.Spaces.GetAreas())
            {
                var aNode = MakeNode(area.Id, area.Name, SpaceNodeType.Area, area);
                foreach (var floor in App.Spaces.GetFloors(area.Id))
                {
                    var fNode = MakeNode(floor.Id, floor.Name, SpaceNodeType.Floor, floor);
                    foreach (var room in App.Spaces.GetRooms(floor.Id, area.Id))
                    {
                        fNode.Children.Add(MakeNode(room.Id, room.Name, SpaceNodeType.Room, room));
                    }
                    aNode.Children.Add(fNode);
                }
                // 直挂 Area 的房间（FloorId 为空）
                foreach (var room in App.Spaces.GetRooms(null, area.Id))
                {
                    aNode.Children.Add(MakeNode(room.Id, room.Name, SpaceNodeType.Room, room));
                }
                nodes.Add(aNode);
            }
            TreeNodes = nodes;
        }

        private SpaceNodeViewModel MakeNode(string id, string name, SpaceNodeType type, object model)
        {
            var n = new SpaceNodeViewModel
            {
                Id = id,
                Name = name,
                NodeType = type,
                Model = model,
                IsExpanded = true
            };
            n.RequestDelete += DeleteNode;
            n.RequestCopy += CopyNode;
            n.RequestAdd += nd => SpaceEditRequested?.Invoke(nd, true);
            n.RequestEdit += nd => SpaceEditRequested?.Invoke(nd, false);
            return n;
        }

        private void DeleteNode(SpaceNodeViewModel n)
        {
            switch (n.NodeType)
            {
                case SpaceNodeType.Area:
                    App.Spaces.DeleteArea(n.Id);
                    break;
                case SpaceNodeType.Floor:
                    App.Spaces.DeleteFloor(n.Id);
                    break;
                case SpaceNodeType.Room:
                    App.Spaces.DeleteRoom(n.Id);
                    break;
            }
            // SpacesChanged → BuildTree
        }

        private void CopyNode(SpaceNodeViewModel n)
        {
            switch (n.NodeType)
            {
                case SpaceNodeType.Area:
                    App.Spaces.AddArea(new Area { Name = n.Name + "(副本)" });
                    break;
                case SpaceNodeType.Floor:
                    if (n.Model is Floor f)
                        App.Spaces.AddFloor(new Floor
                        {
                            AreaId = f.AreaId,
                            Name = f.Name + "(副本)",
                            LevelIndex = f.LevelIndex,
                            OrderIndex = f.OrderIndex
                        });
                    break;
                case SpaceNodeType.Room:
                    if (n.Model is Room r)
                        App.Spaces.AddRoom(new Room
                        {
                            AreaId = r.AreaId,
                            FloorId = r.FloorId,
                            Name = r.Name + "(副本)",
                            Code = r.Code,
                            AreaM2 = r.AreaM2,
                            OrderIndex = r.OrderIndex
                        });
                    break;
            }
        }

        // ===================== 选中节点 → 加载页面 =====================

        partial void OnSelectedNodeChanged(SpaceNodeViewModel oldValue, SpaceNodeViewModel newValue)
        {
            if (newValue != null) LoadSelectedPage(newValue);
        }

        /// <summary>按选中节点加载组态页面（仅 Room 加载真实画布）</summary>
        public void LoadSelectedPage(SpaceNodeViewModel node)
        {
            if (node == null || node.NodeType != SpaceNodeType.Room)
            {
                Canvas.LoadConfig(null);
                PageTitle = "控制页面";
                _currentConfig = null;
                return;
            }

            if (node.Model is Room room)
            {
                PageTitle = room.Name;
                var cfg = App.ControlPages.GetBySpaceId(room.Id);
                if (cfg == null)
                    cfg = new ControlPageConfig { SpaceId = room.Id, Name = room.Name };
                _currentConfig = cfg;
                Canvas.LoadConfig(cfg);
            }
        }

        [RelayCommand]
        private void LoadSelectedPage()
        {
            if (SelectedNode != null) LoadSelectedPage(SelectedNode);
        }

        // ===================== 模式 / 页面管理 =====================

        [RelayCommand]
        private void ToggleModeCommand() => App.Permissions.ToggleMode();

        [RelayCommand]
        private void OpenPageManageCommand() => PageManage.IsOpen = !PageManage.IsOpen;

        // ===================== 设备添加 / 布局保存 =====================

        /// <summary>设计模式下向当前页面添加设备控件</summary>
        public void AddDevice(DevicePoint point)
        {
            if (point == null) return;
            var cfg = EnsureCurrentConfig();
            if (cfg == null) return;

            var wc = new WidgetConfig
            {
                DevicePointId = point.Id,
                Kind = WidgetConfig.FromDeviceType(point.DeviceType),
                Label = point.Name,
                X = 40 + Canvas.Widgets.Count * 24,
                Y = 40 + Canvas.Widgets.Count * 24,
                Width = 170,
                Height = 130
            };
            cfg.Widgets.Add(wc);
            var vm = new WidgetViewModel(wc, point, _knx, cfg);
            vm.InitFromDevicePoint();
            Canvas.Widgets.Add(vm);
            Canvas.ShowEmptyHint = false;
        }

        private ControlPageConfig EnsureCurrentConfig()
        {
            if (_currentConfig != null) return _currentConfig;
            if (SelectedNode != null && SelectedNode.Model is Room room)
            {
                _currentConfig = App.ControlPages.GetBySpaceId(room.Id)
                    ?? new ControlPageConfig { SpaceId = room.Id, Name = room.Name };
            }
            return _currentConfig;
        }

        /// <summary>保存当前画布布局（位置 / 尺寸 / 控件列表）到 controlpages.json</summary>
        [RelayCommand]
        private void SaveLayoutCommand()
        {
            var cfg = EnsureCurrentConfig();
            if (cfg == null) return;
            App.ControlPages.Save(cfg);
        }

        // ===================== KNX 报文路由 =====================

        /// <summary>把一条 KNX 报文按状态地址分发到匹配控件</summary>
        public void HandleGroupMessage(string address, string value)
        {
            if (string.IsNullOrEmpty(address)) return;
            foreach (var w in Canvas.Widgets)
            {
                if (string.Equals(w.StatusAddress, address, System.StringComparison.OrdinalIgnoreCase))
                    w.UpdateFromValue(value);
            }
        }

        // ===================== 语言刷新 =====================

        public void RefreshLanguage() => BuildTree();
    }
}
