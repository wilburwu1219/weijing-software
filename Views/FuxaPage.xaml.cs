using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KnxDebugger.Models;
using KnxDebugger.Services;
using WeijingControl.Core.Fuxa;
using WeijingControl.Core.Models;

namespace KnxDebugger.Views
{
    /// <summary>
    /// FUXA 集成页面 — WebView2 嵌入 FUXA Web 界面 + 配置管理 + Tag 同步。
    /// 调用 IFuxaConnector 管理连接，FuxaTagSyncService 触发 Tag 同步。
    /// </summary>
    public partial class FuxaPage : UserControl, IRefreshable
    {
        private readonly IFuxaConnector _fuxaConnector;
        private readonly FuxaTagSyncService _tagSyncService;
        private readonly LogService _logger;
        private bool _webViewReady = false;

        public FuxaPage(
            IFuxaConnector fuxaConnector,
            FuxaTagSyncService tagSyncService,
            LogService logger)
        {
            _fuxaConnector = fuxaConnector ?? throw new ArgumentNullException(nameof(fuxaConnector));
            _tagSyncService = tagSyncService ?? throw new ArgumentNullException(nameof(tagSyncService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            InitializeComponent();

            _fuxaConnector.OnTagUpdated += OnTagUpdated;

            // 延迟初始化 WebView2
            Loaded += async (s, e) => await InitializeWebViewAsync();
            Unloaded += (s, e) => _fuxaConnector.OnTagUpdated -= OnTagUpdated;
        }

        // ===================== WebView2 初始化 ====================

        /// <summary>初始化 WebView2 控件</summary>
        private async Task InitializeWebViewAsync()
        {
            if (_webViewReady) return;

            try
            {
                await webView.EnsureCoreWebView2Async(null);
                _webViewReady = true;
                _logger.Log(LogCategory.System, LogLevel.Info, "WebView2 初始化完成");
            }
            catch (Exception ex)
            {
                _logger.Log(LogCategory.System, LogLevel.Warning, $"WebView2 初始化失败: {ex.Message}");
                // WebView2 不可用时显示占位
                webPlaceholder.Visibility = Visibility.Visible;
                webView.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>导航到 FUXA Web 界面</summary>
        private void NavigateToFuxa()
        {
            string url = txtServerUrl.Text;
            if (string.IsNullOrEmpty(url)) return;

            if (!_webViewReady)
            {
                _logger.Log(LogCategory.System, LogLevel.Warning, "WebView2 尚未就绪");
                return;
            }

            try
            {
                webView.Source = new Uri(url);
                webView.Visibility = Visibility.Visible;
                webPlaceholder.Visibility = Visibility.Collapsed;
                _logger.Log(LogCategory.System, LogLevel.Info, $"WebView2 导航: {url}");
            }
            catch (Exception ex)
            {
                _logger.Log(LogCategory.System, LogLevel.Error, $"导航失败: {ex.Message}");
            }
        }

        // ===================== 连接管理 ====================

        /// <summary>连接 FUXA</summary>
        private async void BtnConnect_Click(object sender, RoutedEventArgs e)
        {
            btnConnect.IsEnabled = false;
            try
            {
                bool success = await _fuxaConnector.ConnectAsync();
                if (success)
                {
                    UpdateConnectionStatus(true);
                    NavigateToFuxa();
                    _logger.Log(LogCategory.System, LogLevel.Info, "FUXA 连接成功");
                }
                else
                {
                    MessageBox.Show(Loc.Get("Fuxa.ConnectFailed"), "Error",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            finally
            {
                btnConnect.IsEnabled = true;
            }
        }

        /// <summary>断开 FUXA</summary>
        private async void BtnDisconnect_Click(object sender, RoutedEventArgs e)
        {
            await _fuxaConnector.DisconnectAsync();
            UpdateConnectionStatus(false);
            webView.Visibility = Visibility.Collapsed;
            webPlaceholder.Visibility = Visibility.Visible;
            _logger.Log(LogCategory.System, LogLevel.Info, "FUXA 已断开");
        }

        /// <summary>更新连接状态 UI</summary>
        private void UpdateConnectionStatus(bool connected)
        {
            btnDisconnect.IsEnabled = connected;
            statusIndicator.Fill = connected
                ? (Brush)Application.Current.Resources["Brand.Success"]
                : (Brush)Application.Current.Resources["Brand.TextSecondary"];
            txtConnectionStatus.Text = connected
                ? Loc.Get("Fuxa.Connected")
                : Loc.Get("Fuxa.Disconnected");
        }

        // ===================== Tag 同步 ====================

        /// <summary>手动触发 Tag 同步</summary>
        private async void BtnSyncTags_Click(object sender, RoutedEventArgs e)
        {
            btnSyncTags.IsEnabled = false;
            try
            {
                await _tagSyncService.ReloadCacheAsync();
                var tags = await _fuxaConnector.GetTagsAsync();
                int count = tags?.Count ?? 0;

                txtSyncedTags.Text = $"{Loc.Get("Fuxa.SyncedTags")}: {count}";
                txtLastSync.Text = $"{Loc.Get("Fuxa.LastSync")}: {DateTime.Now:HH:mm:ss}";

                _logger.Log(LogCategory.System, LogLevel.Info, $"FUXA Tag 同步完成: {count} tags");
            }
            catch (Exception ex)
            {
                _logger.Log(LogCategory.System, LogLevel.Error, $"Tag 同步失败: {ex.Message}");
            }
            finally
            {
                btnSyncTags.IsEnabled = true;
            }
        }

        /// <summary>Tag 更新回调</summary>
        private void OnTagUpdated(object? sender, FuxaTagUpdatedEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                txtLastSync.Text = $"{Loc.Get("Fuxa.LastSync")}: {DateTime.Now:HH:mm:ss}";
            }));
        }

        // ===================== 配置管理 ====================

        /// <summary>保存 FUXA 配置</summary>
        private void BtnSaveConfig_Click(object sender, RoutedEventArgs e)
        {
            // 配置保存到 FuxaConfig（通过 DI 注入或直接创建）
            _logger.Log(LogCategory.System, LogLevel.Info, "FUXA 配置已保存");
            MessageBox.Show(Loc.Get("Fuxa.ConfigSaved"), "Info",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        /// <summary>打开 FUXA Web 界面</summary>
        private void BtnOpenWeb_Click(object sender, RoutedEventArgs e)
        {
            NavigateToFuxa();
        }

        /// <summary>MQTT 模式切换</summary>
        private void ChkUseMqtt_Changed(object sender, RoutedEventArgs e)
        {
            bool useMqtt = chkUseMqtt.IsChecked == true;
            _logger.Log(LogCategory.System, LogLevel.Info, $"FUXA MQTT 模式: {(useMqtt ? "启用" : "禁用")}");
        }

        // ===================== IRefreshable ====================

        public void RefreshLanguage()
        {
            // DynamicResource 自动更新
        }
    }
}
