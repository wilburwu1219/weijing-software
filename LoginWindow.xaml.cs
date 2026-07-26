using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger
{
    /// <summary>
    /// 登录窗口 —— 由 App.OnStartup 显式创建并显示。
    /// 认证通过后：设置 App.Current.Properties["CurrentUser"] → 打开 MainWindow → 自身关闭。
    /// </summary>
    public partial class LoginWindow : Window
    {
        private readonly AuthService _authService;
        private DispatcherTimer _lockTimer;

        public LoginWindow(AuthService authService)
        {
            _authService = authService ?? throw new ArgumentNullException(nameof(authService));

            InitializeComponent();

            Loaded += LoginWindow_Loaded;
        }

        private void LoginWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // 应用当前语言按钮显示
            btnLang.Content = Loc.Current == Loc.ZH_CN ? "EN" : "中文";

            // 恢复"记住我"用户名
            try
            {
                var session = _authService.LoadRememberedUser();
                if (session != null && !string.IsNullOrEmpty(session.LastUserName))
                {
                    txtUsername.Text = session.LastUserName;
                    chkRemember.IsChecked = session.RememberMe;
                    txtPassword.Focus();
                }
                else
                {
                    txtUsername.Focus();
                }
            }
            catch
            {
                txtUsername.Focus();
            }

            // 应用 LOGO（若已配置）
            try
            {
                var app = Application.Current;
                if (app != null)
                {
                    var res = app.Resources["Brand.LogoPath"];
                    if (res is BitmapImage bi)
                    {
                        imgLogo.Source = bi;
                        imgLogo.Visibility = Visibility.Visible;
                        txtLogoFallback.Visibility = Visibility.Collapsed;
                    }
                    // 品牌名
                    if (app.Resources["App.Title"] is string title && !string.IsNullOrEmpty(title))
                    {
                        txtBrand.Text = title;
                    }
                }
            }
            catch
            {
                // ignore
            }
        }

        // ===================== 事件 =====================

        private void TxtPassword_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                BtnLogin_Click(sender, e);
            }
        }

        private async void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            txtError.Text = string.Empty;

            if (_authService.IsLocked())
            {
                StartLockCountdown();
                return;
            }

            string username = txtUsername.Text?.Trim() ?? string.Empty;
            string password = txtPassword.Password ?? string.Empty;

            btnLogin.IsEnabled = false;
            try
            {
                var (ok, errorCode) = await _authService.LoginAsync(username, password);
                if (ok)
                {
                    // 记录 session
                    _authService.SaveRememberedUser(username, chkRemember.IsChecked == true);

                    // 用户信息挂到 App.Current.Properties
                    if (Application.Current != null)
                    {
                        Application.Current.Properties["CurrentUser"] = _authService.CurrentUser;
                    }

                    // 打开主窗口
                    var main = new MainWindow();
                    if (Application.Current != null)
                    {
                        Application.Current.MainWindow = main;
                    }
                    main.Show();

                    Close();
                    return;
                }

                switch (errorCode)
                {
                    case "EmptyInput":
                        txtError.Text = Loc.Get("Login.ErrorEmpty");
                        break;
                    case "Locked":
                        StartLockCountdown();
                        break;
                    default:
                        txtError.Text = Loc.Get("Login.ErrorBadCredentials");
                        if (_authService.IsLocked())
                        {
                            StartLockCountdown();
                        }
                        break;
                }
            }
            finally
            {
                if (!_authService.IsLocked())
                {
                    btnLogin.IsEnabled = true;
                }
            }
        }

        /// <summary>启动 1s 计时器刷新锁定倒计时</summary>
        private void StartLockCountdown()
        {
            btnLogin.IsEnabled = false;
            UpdateLockText();

            _lockTimer?.Stop();
            _lockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _lockTimer.Tick += (s, e) =>
            {
                UpdateLockText();
                if (!_authService.IsLocked())
                {
                    _lockTimer.Stop();
                    _lockTimer = null;
                    btnLogin.IsEnabled = true;
                    txtError.Text = string.Empty;
                }
            };
            _lockTimer.Start();
        }

        private void UpdateLockText()
        {
            int sec = _authService.GetLockRemainingSeconds();
            if (sec > 0)
            {
                txtError.Text = Loc.GetText("Login.ErrorLocked", sec);
            }
        }

        private void BtnLang_Click(object sender, RoutedEventArgs e)
        {
            string next = Loc.Current == Loc.ZH_CN ? Loc.EN_US : Loc.ZH_CN;
            Loc.SetLanguage(next);
            btnLang.Content = next == Loc.ZH_CN ? "EN" : "中文";
        }
    }
}
