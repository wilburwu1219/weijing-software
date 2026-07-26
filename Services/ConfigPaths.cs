using System;
using System.IO;

namespace KnxDebugger.Services
{
    /// <summary>
    /// 全局路径入口 —— 所有服务的持久化路径统一走这里，避免硬编码旧目录。
    /// Root 指向 %LOCALAPPDATA%/WeijingControl/。
    /// </summary>
    public static class ConfigPaths
    {
        /// <summary>根目录 %LOCALAPPDATA%/WeijingControl/</summary>
        public static readonly string Root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WeijingControl");

        /// <summary>旧目录 %LOCALAPPDATA%/KnxDebugger/（仅供 PathMigration 使用）</summary>
        public static readonly string LegacyRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "KnxDebugger");

        /// <summary>config 子目录</summary>
        public static readonly string ConfigDir = Path.Combine(Root, "config");

        /// <summary>history 子目录</summary>
        public static readonly string HistoryDir = Path.Combine(Root, "history");

        /// <summary>backup 子目录</summary>
        public static readonly string BackupDir = Path.Combine(Root, "backup");

        /// <summary>assets 子目录（存放 LOGO 等资源）</summary>
        public static readonly string AssetsDir = Path.Combine(Root, "assets");

        /// <summary>users.json</summary>
        public static readonly string UsersJson = Path.Combine(ConfigDir, "users.json");

        /// <summary>device_points.json</summary>
        public static readonly string DevicePointsJson = Path.Combine(ConfigDir, "device_points.json");

        /// <summary>schedules.json（旧的 tasks）</summary>
        public static readonly string TasksJson = Path.Combine(ConfigDir, "schedules.json");

        /// <summary>scenes.json</summary>
        public static readonly string ScenesJson = Path.Combine(ConfigDir, "scenes.json");

        /// <summary>commands.json</summary>
        public static readonly string CommandsJson = Path.Combine(ConfigDir, "commands.json");

        /// <summary>spaces.json（区域/楼层/房间）</summary>
        public static readonly string SpacesJson = Path.Combine(ConfigDir, "spaces.json");

        /// <summary>license.json</summary>
        public static readonly string LicenseJson = Path.Combine(ConfigDir, "license.json");

        /// <summary>branding.json（主题 + LOGO + 品牌名）</summary>
        public static readonly string BrandingJson = Path.Combine(ConfigDir, "branding.json");

        /// <summary>session.json（记住我）</summary>
        public static readonly string SessionJson = Path.Combine(ConfigDir, "session.json");

        /// <summary>settings.json（连接/语言等应用级设置，历史沿用）</summary>
        public static readonly string SettingsJson = Path.Combine(Root, "settings.json");

        /// <summary>crash.log</summary>
        public static readonly string CrashLog = Path.Combine(Root, "crash.log");

        /// <summary>迁移完成标记文件</summary>
        public static readonly string MigratedFlag = Path.Combine(Root, ".migrated");

        /// <summary>
        /// 确保基础目录存在（Root / config / assets / backup / history）。
        /// </summary>
        public static void EnsureDirectories()
        {
            try
            {
                Directory.CreateDirectory(Root);
                Directory.CreateDirectory(ConfigDir);
                Directory.CreateDirectory(HistoryDir);
                Directory.CreateDirectory(BackupDir);
                Directory.CreateDirectory(AssetsDir);
            }
            catch
            {
                // 建目录失败在 OnStartup 的 crash.log 兜底里再处理
            }
        }
    }
}
