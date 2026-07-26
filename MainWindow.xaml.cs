using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Knx.Falcon;
using KnxDebugger.Models;
using KnxDebugger.Services;
using KnxDebugger.Views;
using Newtonsoft.Json;

namespace KnxDebugger
{
    /// <summary>
    /// MainWindow — 薄壳窗口，仅负责导航、服务初始化、全局状态栏和底部日志栏。
    /// 业务逻辑由各 UserControl 页面承载。左侧导航为固定 5 项主菜单。
    /// </summary>
    public partial class MainWindow : Window
    {
        // ===================== 服务字段 ====================

        private readonly KnxService _knx;
        private readonly LogService _logger;
        private readonly DevicePointService _devicePoints;
        private readonly HistoryService _history;
        private readonly ScheduleService _schedules;
        private readonly StatusManager _statusManager;
        private readonly ExecutionEngine _engine;
        private ConnectionPage _connectionPage;

        // ===================== 页面字典 ====================

        private readonly Dictionary<string, UserControl> _pages = new Dictionary<string, UserControl>();

        // ===================== 导航状态 ====================

        private string _currentPageKey = "control";
        private bool _cleanedUp = false;

        // ===================== 设置属性 ====================

        /// <summary>IP 隧道连接地址（由 ConnectionPage 读写）</summary>
        public string IpTunnelIp { get; set; } = "192.168.1.100";
        /// <summary>IP 隧道连接端口</summary>
        public string IpTunnelPort { get; set; } = "3671";
        /// <summary>IP 路由本机地址</summary>
        public string IpRouteLocal { get; set; } = "";
        /// <summary>最近一次连接状态（用于语言切换后刷新）</summary>
        private BusConnectionState _lastConnState = BusConnectionState.Closed;

        // ===================== 构造函数 ====================

        public MainWindow()
        {
            try
            {
                InitializeComponent();

                // ---- 服务初始化（按依赖顺序，参考 ARCHITECTURE.md 8.3 节）----

                // 1. KnxService（无依赖）
                _knx = new KnxService();

                // 2. LogService（无依赖）— 订阅 KnxService.LogMessage
                _logger = new LogService();
                _logger.SubscribeKnxLogs(_knx);

                // 3. DevicePointService（无依赖）— 加载持久化数据
                _devicePoints = new DevicePointService();
                _devicePoints.Load();

                // 4. HistoryService（无依赖）
                _history = new HistoryService();

                // 5. StatusManager（依赖 1,3,4）— 开始监听总线
                _statusManager = new StatusManager(_knx, _devicePoints, _history, _logger);
                _statusManager.Start();

                // 6. ScheduleService（依赖 1,3,2）— 加载持久化数据并启动定时器
                _schedules = new ScheduleService(_knx, _devicePoints, _logger);
                _schedules.Load();
                _schedules.Start();

                // 7. ExecutionEngine（依赖 1）
                _engine = new ExecutionEngine(_knx);

                // ---- 事件订阅 ----
                _knx.ConnectionStateChanged += OnConnectionStateChanged;
                _knx.CountersChanged += OnCountersChanged;
                _logger.OnLogAdded += OnLogAdded;

                // ---- 绑定底部日志栏 ----
                lbSystemLog.ItemsSource = _logger.Logs;

                // ---- 页面创建 ----
                _pages["control"] = new ControlPage(_knx, _devicePoints);
                _pages["tasks"]   = new TaskPage(_schedules, _devicePoints, _logger);
                _pages["chart"]   = new ChartPage(_history, _devicePoints);
                _pages["record"]  = new RecordPage(_logger, _knx);
                _pages["user"]    = new UserManagementPage(_logger);

                var dataPage = new DataManagementPage(_devicePoints, _knx, _logger);
                dataPage.RequestNavigateToDevicePoints += () => ShowPage("points");
                _pages["data"]    = dataPage;

                // 调试工具页面（无主导航入口，但保留可从其它页面跳转）
                _pages["points"]    = new DevicePointsPage(_devicePoints, _knx, _logger);

                var connectionPage = new ConnectionPage(_knx, _logger);
                _connectionPage = connectionPage;
                _pages["connection"]= connectionPage;
                _pages["monitor"]   = new MonitorPage(_knx, _logger);
                _pages["commands"]  = new CommandsPage(_knx, _engine, _logger);
                _pages["quicksend"] = new QuickSendPage(_knx, _logger);
                _pages["scan"]      = new ScanPage(_knx, _logger);

                // 设置页面 —— 惰性创建，需要注入现有 UserManagementPage / DevicePointsPage / TaskPage 实例
                _pages["settings"] = new SettingsPage(
                    App.Spaces,
                    App.Theme,
                    App.Auth,
                    _pages["user"],
                    _pages["points"],
                    _pages["tasks"]);

                // ---- 加载设置 ----
                LoadSettings();

                // ---- 启动时钟 ----
                var clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                clockTimer.Tick += (s, e) => UpdateClock();
                clockTimer.Start();

                // ---- 显示默认页面（控制页面） ----
                ShowPage("control");

                // ---- 显示当前登录用户 ----
                UpdateCurrentUserDisplay();

                // ---- 启动日志 ----
                _logger.Log(LogCategory.System, LogLevel.Info, Loc.Get("Log.System.Started"));
                _logger.Log(LogCategory.System, LogLevel.Info, Loc.Get("Log.System.SelectConnection"));
            }
            catch (Exception ex)
            {
                App.WriteLog($"[MainWindow构造异常] {ex.Message}\n{ex.StackTrace}");
                MessageBox.Show(Loc.GetText("Msg.InitFailed", ex.Message, ex.StackTrace),
                    Loc.Get("Msg.InitFailedTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ===================== 导航 ====================

        /// <summary>主导航点击（固定 5 项）</summary>
        private void Nav_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            string key = btn.Tag?.ToString() ?? "";
            if (string.IsNullOrEmpty(key)) return;

            ResetMainNavStyles();
            btn.Style = (Style)FindResource("NavButtonActive");
            ShowPage(key);
        }

        /// <summary>显示指定页面</summary>
        private void ShowPage(string key)
        {
            _currentPageKey = key;
            if (_pages.TryGetValue(key, out var page))
            {
                contentArea.Content = page;
            }
            else
            {
                // 页面尚未实现，显示占位内容
                contentArea.Content = CreatePlaceholder(key);
            }
        }

        /// <summary>重置主导航按钮样式</summary>
        private void ResetMainNavStyles()
        {
            navControl.Style = (Style)FindResource("NavButton");
            navTasks.Style = (Style)FindResource("NavButton");
            navChart.Style = (Style)FindResource("NavButton");
            navRecord.Style = (Style)FindResource("NavButton");
            navData.Style = (Style)FindResource("NavButton");
        }

        /// <summary>创建占位页面（页面未实现时显示）</summary>
        private object CreatePlaceholder(string key)
        {
            string title = key switch
            {
                "control" => Loc.Get("Nav.Control"),
                "tasks" => Loc.Get("Nav.Tasks"),
                "chart" => Loc.Get("Nav.Chart"),
                "record" => Loc.Get("Nav.Record"),
                "user" => Loc.Get("Nav.User"),
                "data" => Loc.Get("Nav.Data"),
                "points" => Loc.Get("Nav.Points"),
                "connection" => Loc.Get("Nav.Connection"),
                "monitor" => Loc.Get("Nav.Monitor"),
                "commands" => Loc.Get("Nav.Commands"),
                "quicksend" => Loc.Get("Nav.QuickSend"),
                "scan" => Loc.Get("Nav.Scan"),
                "settings" => Loc.Get("Nav.Settings"),
                _ => key
            };

            return new TextBlock
            {
                Text = $"{title}\n(页面开发中...)",
                Foreground = (SolidColorBrush)FindResource("Brand.TextSecondary"),
                FontSize = 16,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center
            };
        }

        // ===================== 状态栏更新 ====================

        /// <summary>连接状态变化回调</summary>
        private void OnConnectionStateChanged(string stateName, BusConnectionState state)
        {
            _lastConnState = state;
            Dispatcher.Invoke(() =>
            {
                if (state == BusConnectionState.Connected)
                {
                    statusDot.Fill = (SolidColorBrush)FindResource("Brand.Success");
                    txtConnStatus.Text = Loc.Get("Status.Connected");
                }
                else
                {
                    statusDot.Fill = (SolidColorBrush)FindResource("Brand.Danger");
                    txtConnStatus.Text = (state == BusConnectionState.Broken || state == BusConnectionState.MediumFailure)
                        ? Loc.Get("Status.Broken")
                        : Loc.Get("Status.Disconnected");
                }
            });
        }

        /// <summary>收发计数变化回调</summary>
        private void OnCountersChanged()
        {
            Dispatcher.Invoke(() =>
            {
                txtSendCount.Text = _knx.SendCount.ToString();
                txtRecvCount.Text = _knx.ReceiveCount.ToString();
            });
        }

        /// <summary>更新时钟</summary>
        private void UpdateClock()
        {
            txtClock.Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        // ===================== 底部日志栏 ====================

        /// <summary>日志添加回调 — 自动滚动到底部</summary>
        private void OnLogAdded(LogEntry entry)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (lbSystemLog.Items.Count > 0)
                {
                    lbSystemLog.ScrollIntoView(lbSystemLog.Items[lbSystemLog.Items.Count - 1]);
                }
            }));
        }

        /// <summary>清空日志按钮</summary>
        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            _logger.Clear();
        }

        // ===================== 语言切换 ====================

        private void BtnLang_Click(object sender, RoutedEventArgs e)
        {
            string next = Loc.Current == Loc.ZH_CN ? Loc.EN_US : Loc.ZH_CN;
            Loc.SetLanguage(next);
            btnLang.Content = next == Loc.ZH_CN ? "EN" : "中文";
            SaveSettings();
            OnLanguageChanged();
        }

        // ===================== 退出登录 ====================

        /// <summary>
        /// 退出登录 —— 确认后：清 CurrentUser → 重启显示 LoginWindow → 关闭本窗口。
        /// </summary>
        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(Loc.Get("Msg.ConfirmLogout"),
                Loc.Get("Top.Logout"),
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes) return;

            try
            {
                App.Auth?.Logout();
                if (Application.Current != null)
                {
                    Application.Current.Properties["CurrentUser"] = null;
                }

                // 保存并释放当前窗口的资源
                SaveSettings();
                _schedules?.Stop();
                _statusManager?.Stop();
                _history?.Flush();
                _engine?.Stop();
                _knx?.Dispose();

                // 打开新的登录窗口
                var login = new LoginWindow(App.Auth ?? new AuthService(new LocalPermanentAuthorizationProvider()));
                login.Show();

                // 避免 OnClosing 再次执行清理
                _cleanedUp = true;
                Close();
            }
            catch (Exception ex)
            {
                App.WriteLog($"[Logout] {ex.Message}");
            }
        }

        // ===================== 当前用户显示 ====================

        /// <summary>把当前登录用户名显示在顶部状态栏</summary>
        private void UpdateCurrentUserDisplay()
        {
            try
            {
                string name = "-";
                if (Application.Current?.Properties["CurrentUser"] is UserInfo u
                    && !string.IsNullOrEmpty(u.Username))
                {
                    name = u.Username;
                }
                else if (App.Auth?.CurrentUser != null && !string.IsNullOrEmpty(App.Auth.CurrentUser.Username))
                {
                    name = App.Auth.CurrentUser.Username;
                }
                txtCurrentUser.Text = name;
            }
            catch (Exception ex)
            {
                App.WriteLog($"[UpdateCurrentUserDisplay] {ex.Message}");
            }
        }

        /// <summary>语言切换后刷新代码侧已设置的动态文字</summary>
        private void OnLanguageChanged()
        {
            // 刷新连接状态文字
            if (_lastConnState == BusConnectionState.Connected)
            {
                txtConnStatus.Text = Loc.Get("Status.Connected");
            }
            else if (_lastConnState == BusConnectionState.Broken ||
                     _lastConnState == BusConnectionState.MediumFailure)
            {
                txtConnStatus.Text = Loc.Get("Status.Broken");
            }
            else
            {
                txtConnStatus.Text = Loc.Get("Status.Disconnected");
            }

            _logger.Log(LogCategory.System, LogLevel.Info, Loc.Get("Log.System.LangChanged"));

            // 刷新所有页面的 DataGrid 列头等代码侧文字
            foreach (var page in _pages.Values)
            {
                if (page is IRefreshable refreshable)
                    refreshable.RefreshLanguage();
            }
        }

        // ===================== 配置持久化 ====================

        private void SaveSettings()
        {
            try
            {
                // 从 ConnectionPage 读取连接设置
                if (_connectionPage != null)
                {
                    IpTunnelIp = _connectionPage.TunnelIp;
                    IpTunnelPort = _connectionPage.TunnelPort;
                    IpRouteLocal = _connectionPage.RouteLocalIp;
                }

                var settings = new
                {
                    language = Loc.Current,
                    ipTunnelIp = IpTunnelIp,
                    ipTunnelPort = IpTunnelPort,
                    ipRouteLocal = IpRouteLocal
                };
                string json = JsonConvert.SerializeObject(settings, Formatting.Indented);
                Directory.CreateDirectory(ConfigPaths.Root);
                File.WriteAllText(ConfigPaths.SettingsJson, json, Encoding.UTF8);
            }
            catch { }
        }

        private void LoadSettings()
        {
            try
            {
                string lang = Loc.ZH_CN;
                if (File.Exists(ConfigPaths.SettingsJson))
                {
                    var json = File.ReadAllText(ConfigPaths.SettingsJson, Encoding.UTF8);
                    var settings = JsonConvert.DeserializeObject<dynamic>(json);

                    lang = settings.language ?? Loc.ZH_CN;
                    IpTunnelIp = settings.ipTunnelIp ?? "192.168.1.100";
                    IpTunnelPort = settings.ipTunnelPort ?? "3671";
                    IpRouteLocal = settings.ipRouteLocal ?? "";
                }

                // 应用语言设置
                Loc.SetLanguage(lang);
                btnLang.Content = lang == Loc.ZH_CN ? "EN" : "中文";

                // 同步设置到 ConnectionPage
                if (_connectionPage != null)
                {
                    _connectionPage.TunnelIp = IpTunnelIp;
                    _connectionPage.TunnelPort = IpTunnelPort;
                    _connectionPage.RouteLocalIp = IpRouteLocal;
                }
            }
            catch { }
        }

        // ===================== 窗口关闭 ====================

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!_cleanedUp)
            {
                SaveSettings();
                _schedules?.Stop();
                _statusManager?.Stop();
                _history?.Flush();
                _engine?.Stop();
                _knx?.Dispose();
                _cleanedUp = true;
            }
            base.OnClosing(e);

            // 如果没有其它窗口存活（例如登录窗口打开的情况下），则由 App 显式关闭
            if (Application.Current != null)
            {
                bool anyVisible = false;
                foreach (Window w in Application.Current.Windows)
                {
                    if (w != this && w.IsVisible)
                    {
                        anyVisible = true;
                        break;
                    }
                }
                if (!anyVisible)
                {
                    Application.Current.Shutdown();
                }
            }
        }
    }
}
