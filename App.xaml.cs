using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using KnxDebugger.Services;

namespace KnxDebugger
{
    /// <summary>
    /// 应用入口 ——
    /// OnStartup: 迁移路径 → 确保目录 → ThemeService.ApplyInitial → 创建 AuthService → 授权校验 → 显示 LoginWindow。
    /// ShutdownMode = OnExplicitShutdown：关闭 LoginWindow 不会终止进程。
    /// </summary>
    public partial class App : Application
    {
        /// <summary>全局单例：主题服务</summary>
        public static ThemeService Theme { get; private set; }

        /// <summary>全局单例：认证服务</summary>
        public static AuthService Auth { get; private set; }

        /// <summary>全局单例：空间服务</summary>
        public static SpaceService Spaces { get; private set; }

        /// <summary>全局单例：控制页组态配置服务</summary>
        public static ControlPageService ControlPages { get; private set; }

        /// <summary>全局单例：权限服务（懒加载 —— 首次访问时构造，确保已登录取到当前用户角色）</summary>
        private static PermissionService _permissions;
        public static PermissionService Permissions => _permissions ??= new PermissionService();

        protected override void OnStartup(StartupEventArgs e)
        {
            // 显式关闭模式 —— 关掉 LoginWindow 不退整个进程；由 MainWindow 关闭时统一 Shutdown。
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            // 全局异常
            AppDomain.CurrentDomain.UnhandledException += OnDomainException;
            DispatcherUnhandledException += OnDispatcherException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

            // 1. 目录迁移（旧 KnxDebugger → 新 WeijingControl）
            try
            {
                PathMigration.MigrateIfNeeded();
                ConfigPaths.EnsureDirectories();
            }
            catch (Exception ex)
            {
                WriteLog($"[Startup.Migration] {ex.Message}");
            }

            WriteLog("=== 蔚境智控中控软件 启动 ===");

            // 2. 默认中文（先设一次；MainWindow.LoadSettings 会覆盖用户偏好）
            try { Loc.SetLanguage(Loc.ZH_CN); } catch (Exception ex) { WriteLog($"[Startup.Loc] {ex.Message}"); }

            // 3. 主题
            try
            {
                Theme = new ThemeService();
                Theme.ApplyInitial();
            }
            catch (Exception ex)
            {
                WriteLog($"[Startup.Theme] {ex.Message}");
                Theme ??= new ThemeService();
            }

            // 4. 空间服务
            try
            {
                Spaces = new SpaceService();
                Spaces.Load();
            }
            catch (Exception ex)
            {
                WriteLog($"[Startup.Space] {ex.Message}");
                Spaces ??= new SpaceService();
            }

            // 4.5 控制页组态配置服务
            try
            {
                ControlPages = new ControlPageService();
                ControlPages.Load();
            }
            catch (Exception ex)
            {
                WriteLog($"[Startup.ControlPages] {ex.Message}");
                ControlPages ??= new ControlPageService();
            }

            // 5. 授权服务 & 授权预校验
            Auth = new AuthService(new LocalPermanentAuthorizationProvider());
            _ = Auth.ValidateAuthorizationAsync(); // fire-and-forget

            base.OnStartup(e);

            // 6. 显示登录窗口
            var login = new LoginWindow(Auth);
            login.Show();
        }

        private void OnDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            WriteLog($"[Dispatcher异常] {e.Exception.Message}\n{e.Exception.StackTrace}");
            MessageBox.Show(Loc.GetText("Msg.Exception", e.Exception.Message, ConfigPaths.CrashLog),
                Loc.Get("Msg.ExceptionTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
        }

        private void OnDomainException(object sender, UnhandledExceptionEventArgs e)
        {
            var ex = e.ExceptionObject as Exception;
            WriteLog($"[严重异常] {ex?.Message}\n{ex?.StackTrace}");
            MessageBox.Show(Loc.GetText("Msg.Fatal", ex?.Message, ConfigPaths.CrashLog),
                Loc.Get("Msg.FatalTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
        }

        private void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            WriteLog($"[Task异常] {e.Exception.Message}\n{e.Exception.StackTrace}");
            e.SetObserved();
        }

        /// <summary>
        /// 写 crash.log —— 路径统一走 ConfigPaths.CrashLog。
        /// </summary>
        public static void WriteLog(string msg)
        {
            try
            {
                var dir = Path.GetDirectoryName(ConfigPaths.CrashLog);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.AppendAllText(ConfigPaths.CrashLog,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {msg}\n");
            }
            catch
            {
                // ignore
            }
        }
    }
}
