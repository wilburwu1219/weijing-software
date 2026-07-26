using System;
using System.IO;

namespace KnxDebugger.Services
{
    /// <summary>
    /// 首次启动配置迁移工具 —— 把 %LOCALAPPDATA%/KnxDebugger/ 递归拷贝到 %LOCALAPPDATA%/WeijingControl/。
    /// 使用 .migrated 标记防重入；旧目录保留不删。
    /// </summary>
    public static class PathMigration
    {
        /// <summary>
        /// 若尚未迁移则执行迁移；返回本次是否真的执行了迁移动作。
        /// 迁移失败会写入 crash.log 但不会抛出到调用方。
        /// </summary>
        public static bool MigrateIfNeeded()
        {
            try
            {
                // 确保目标 root 存在（同时创建其它基础目录）
                ConfigPaths.EnsureDirectories();

                // 已迁移过 → 直接返回
                if (File.Exists(ConfigPaths.MigratedFlag))
                    return false;

                // 旧目录不存在 → 视为新装，直接写标记并返回
                if (!Directory.Exists(ConfigPaths.LegacyRoot))
                {
                    MarkMigrated();
                    return false;
                }

                // 递归拷贝
                CopyDir(ConfigPaths.LegacyRoot, ConfigPaths.Root);

                // 写标记
                MarkMigrated();
                return true;
            }
            catch (Exception ex)
            {
                TryWriteCrashLog($"[PathMigration] 失败: {ex.Message}\n{ex.StackTrace}");
                return false;
            }
        }

        /// <summary>
        /// 递归复制目录内容 —— 仅拷贝目标不存在的文件，避免覆盖新目录里已经产生的数据。
        /// </summary>
        private static void CopyDir(string src, string dst)
        {
            if (string.IsNullOrEmpty(src) || string.IsNullOrEmpty(dst)) return;
            if (!Directory.Exists(src)) return;

            Directory.CreateDirectory(dst);

            // 复制文件
            foreach (var file in Directory.GetFiles(src))
            {
                string fileName = Path.GetFileName(file);
                string targetPath = Path.Combine(dst, fileName);

                // 目标已存在 → 跳过，避免覆盖新目录里已经写入的数据
                if (File.Exists(targetPath)) continue;

                try
                {
                    File.Copy(file, targetPath, overwrite: false);
                }
                catch (Exception ex)
                {
                    TryWriteCrashLog($"[PathMigration] 拷贝文件失败 {file}: {ex.Message}");
                }
            }

            // 递归复制子目录
            foreach (var subDir in Directory.GetDirectories(src))
            {
                string subName = Path.GetFileName(subDir);
                if (string.IsNullOrEmpty(subName)) continue;
                CopyDir(subDir, Path.Combine(dst, subName));
            }
        }

        /// <summary>写入迁移完成标记</summary>
        private static void MarkMigrated()
        {
            try
            {
                Directory.CreateDirectory(ConfigPaths.Root);
                File.WriteAllText(ConfigPaths.MigratedFlag,
                    $"migrated at {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
            }
            catch
            {
                // 忽略
            }
        }

        /// <summary>写迁移相关的 crash 日志（尽力而为）</summary>
        private static void TryWriteCrashLog(string message)
        {
            try
            {
                Directory.CreateDirectory(ConfigPaths.Root);
                File.AppendAllText(ConfigPaths.CrashLog,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}\n");
            }
            catch
            {
                // 尽力而为
            }
        }
    }
}
