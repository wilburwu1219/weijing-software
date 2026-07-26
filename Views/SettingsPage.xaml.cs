using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KnxDebugger.Services;
using KnxDebugger.Views.Settings;

namespace KnxDebugger.Views
{
    /// <summary>
    /// 设置总页 —— 左侧目录 TreeView + 右侧 ContentControl。
    /// 已有的 UserManagementPage / DevicePointsPage / TaskPage 由外部注入实例，直接嵌入而不重复创建。
    /// </summary>
    public partial class SettingsPage : UserControl
    {
        private readonly SpaceService _space;
        private readonly ThemeService _theme;
        private readonly AuthService _auth;

        // 由 MainWindow 注入的现有页面实例（避免重复实例化）
        private readonly UserControl _userManagementPage;
        private readonly UserControl _devicePointsPage;
        private readonly UserControl _taskPage;

        // 惰性缓存的新子页面
        private readonly Dictionary<string, UserControl> _cache = new Dictionary<string, UserControl>();

        public SettingsPage(SpaceService space,
                            ThemeService theme,
                            AuthService auth,
                            UserControl userManagementPage,
                            UserControl devicePointsPage,
                            UserControl taskPage)
        {
            _space = space ?? new SpaceService();
            _theme = theme ?? new ThemeService();
            _auth = auth;

            _userManagementPage = userManagementPage;
            _devicePointsPage = devicePointsPage;
            _taskPage = taskPage;

            InitializeComponent();

            BuildMenu();
        }

        // ---- 菜单构建辅助 ----

        /// <summary>
        /// 创建一个"分组"节点（可展开/折叠的父节点）。不设置 Tag，点击只展开/折叠而不导航。
        /// </summary>
        private TreeViewItem MakeGroup(string header)
        {
            var tvi = new TreeViewItem();
            tvi.Header = new TextBlock
            {
                Text = header,
                Foreground = (Brush)Application.Current.Resources["Brand.TextSecondary"],
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(16, 12, 0, 4)
            };
            return tvi;
        }

        /// <summary>
        /// 创建一个"叶子"节点。Tag 保存导航键，点击即导航到对应子页。
        /// </summary>
        private TreeViewItem MakeLeaf(string key, string label)
        {
            var tvi = new TreeViewItem { Tag = key };
            tvi.Header = new TextBlock { Text = label, Margin = new Thickness(8, 0, 0, 0) };
            return tvi;
        }

        /// <summary>
        /// 在代码后置中直接构建 TreeView：空间管理(分组) / 设备管理(叶子) / 用户管理(叶子) / 系统设置(分组)。
        /// </summary>
        private void BuildMenu()
        {
            treeMenu.Items.Clear();

            // 空间管理（分组，含 区域/楼层/房间组）
            var space = MakeGroup(Loc.Get("Settings.GroupSpace"));
            space.Items.Add(MakeLeaf("area", Loc.Get("Settings.MenuArea")));
            space.Items.Add(MakeLeaf("floor", Loc.Get("Settings.MenuFloor")));
            space.Items.Add(MakeLeaf("room", Loc.Get("Settings.MenuRoom")));
            treeMenu.Items.Add(space);

            // 设备管理 / 用户管理：与空间管理平级的叶子，点击直接导航
            treeMenu.Items.Add(MakeLeaf("device", Loc.Get("Settings.MenuDevice")));
            treeMenu.Items.Add(MakeLeaf("user", Loc.Get("Settings.MenuUser")));

            // 系统设置（分组，含 主题/品牌与LOGO/授权信息）
            var sys = MakeGroup(Loc.Get("Settings.GroupSystem"));
            sys.Items.Add(MakeLeaf("theme", Loc.Get("Settings.MenuTheme")));
            sys.Items.Add(MakeLeaf("branding", Loc.Get("Settings.MenuBranding")));
            sys.Items.Add(MakeLeaf("license", Loc.Get("Settings.MenuLicense")));
            treeMenu.Items.Add(sys);

            // 默认展开空间管理，并选中第一个叶子（区域）→ 触发 SelectedItemChanged 显示区域页
            space.IsExpanded = true;
            if (space.Items.Count > 0 && space.Items[0] is TreeViewItem first)
            {
                first.IsSelected = true;
            }
        }

        // ---- 选择 / 交互 ----

        private void TreeMenu_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (treeMenu.SelectedItem is TreeViewItem tvi && tvi.Tag is string key)
            {
                ShowSubPage(key);
            }
            // 分组节点的 Tag 为 null，不导航（仅展开/折叠由点击处理）
        }

        /// <summary>
        /// 点击分组标题（Tag 为 null）时切换展开/折叠，不导航。
        /// 每次物理点击均触发，因此可反复展开/折叠，且不干扰子项选择。
        /// </summary>
        private void TreeMenu_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var hit = FindAncestor<TreeViewItem>(e.OriginalSource as DependencyObject);
            if (hit != null && !(hit.Tag is string))
            {
                hit.IsExpanded = !hit.IsExpanded;
            }
        }

        private static T FindAncestor<T>(DependencyObject obj) where T : DependencyObject
        {
            while (obj != null && !(obj is T))
            {
                obj = VisualTreeHelper.GetParent(obj);
            }
            return obj as T;
        }

        // ---- 子页路由（业务逻辑，勿改） ----

        private void ShowSubPage(string key)
        {
            UserControl page = key switch
            {
                "area" => GetOrCreate("area", () => new AreaSettingsPage(_space)),
                "floor" => GetOrCreate("floor", () => new FloorSettingsPage(_space)),
                "room" => GetOrCreate("room", () => new RoomSettingsPage(_space)),
                "device" => _devicePointsPage,
                // 移除 task - 时间表管理已在主导航保留
                "user" => _userManagementPage,
                "theme" => GetOrCreate("theme", () => new ThemeSettingsPage(_theme)),
                "branding" => GetOrCreate("branding", () => new BrandingSettingsPage(_theme)),
                "license" => GetOrCreate("license", () => new LicenseInfoPage(_auth)),
                _ => null
            };

            ctnDetail.Content = page;
        }

        private UserControl GetOrCreate(string key, Func<UserControl> factory)
        {
            if (!_cache.TryGetValue(key, out var uc))
            {
                uc = factory();
                _cache[key] = uc;
            }
            return uc;
        }
    }
}
