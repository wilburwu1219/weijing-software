using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;
using Newtonsoft.Json;

namespace KnxDebugger.Views
{
    /// <summary>
    /// 数据管理页面 — 数据备份/恢复/固件升级/C2L/L2C同步/设备配置。
    /// 对应 DEMO 的 data.html。
    /// </summary>
    public partial class DataManagementPage : UserControl, IRefreshable
    {
        private readonly DevicePointService _devicePoints;
        private readonly KnxService _knx;
        private readonly LogService _logger;
        private readonly string _backupDir;

        /// <summary>请求导航到设备点位配置页面</summary>
        public event Action RequestNavigateToDevicePoints;

        public DataManagementPage(DevicePointService devicePoints, KnxService knx, LogService logger)
        {
            _devicePoints = devicePoints;
            _knx = knx;
            _logger = logger;

            InitializeComponent();

            _backupDir = ConfigPaths.BackupDir;
        }

        // ===================== 按钮事件 ====================

        private void BtnBackup_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Directory.CreateDirectory(_backupDir);

                string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string backupPath = Path.Combine(_backupDir, $"backup_{timestamp}.json");

                // 备份设备点位
                var backup = new
                {
                    backupTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    devicePoints = _devicePoints.Points
                };

                string json = JsonConvert.SerializeObject(backup, Formatting.Indented);
                File.WriteAllText(backupPath, json, Encoding.UTF8);

                _logger.Log(LogCategory.System, LogLevel.Info, Loc.Get("Data.BackupSuccess") + $": {backupPath}");
                MessageBox.Show(Loc.Get("Data.BackupSuccess") + $"\n{backupPath}", Loc.Get("Data.Title"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                _logger.Log(LogCategory.System, LogLevel.Error, Loc.GetText("Data.BackupFailed", ex.Message));
                MessageBox.Show(Loc.GetText("Data.BackupFailed", ex.Message), Loc.Get("Data.Title"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnRecovery_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "JSON Files|*.json",
                InitialDirectory = _backupDir
            };

            if (dlg.ShowDialog() == true)
            {
                try
                {
                    string json = File.ReadAllText(dlg.FileName, Encoding.UTF8);
                    var backup = JsonConvert.DeserializeObject<dynamic>(json);

                    // 恢复设备点位
                    if (backup.devicePoints != null)
                    {
                        var points = backup.devicePoints.ToObject<System.Collections.Generic.List<DevicePoint>>();
                        if (points != null)
                        {
                            _devicePoints.Points.Clear();
                            _devicePoints.Points.AddRange(points);
                            _devicePoints.Save();
                        }
                    }

                    _logger.Log(LogCategory.System, LogLevel.Info, Loc.Get("Data.RecoverySuccess"));
                    MessageBox.Show(Loc.Get("Data.RecoverySuccess"), Loc.Get("Data.Title"),
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    _logger.Log(LogCategory.System, LogLevel.Error, Loc.GetText("Data.RecoveryFailed", ex.Message));
                    MessageBox.Show(Loc.GetText("Data.RecoveryFailed", ex.Message), Loc.Get("Data.Title"),
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnUpgrade_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Firmware Files|*.bin;*.hex;*.knsu|All Files|*.*"
            };

            if (dlg.ShowDialog() == true)
            {
                var result = MessageBox.Show(
                    $"Selected: {Path.GetFileName(dlg.FileName)}\n\nUpgrade firmware? This may take a few minutes.",
                    Loc.Get("Data.Upgrade"),
                    MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    _logger.Log(LogCategory.System, LogLevel.Info, $"Firmware upgrade started: {dlg.FileName}");
                    MessageBox.Show("Firmware upgrade is not available in this version.", Loc.Get("Data.Upgrade"),
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }

        private void BtnC2L_Click(object sender, RoutedEventArgs e)
        {
            // C2L: Cloud to Local sync (simulated)
            _logger.Log(LogCategory.System, LogLevel.Info, "C2L sync started");
            MessageBox.Show(Loc.Get("Data.SyncSuccess") + "\n(C2L sync is simulated in this version.)",
                Loc.Get("Data.C2L"), MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnL2C_Click(object sender, RoutedEventArgs e)
        {
            // L2C: Local to Cloud sync (simulated)
            _logger.Log(LogCategory.System, LogLevel.Info, "L2C sync started");
            MessageBox.Show(Loc.Get("Data.SyncSuccess") + "\n(L2C sync is simulated in this version.)",
                Loc.Get("Data.L2C"), MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnDeviceConfig_Click(object sender, RoutedEventArgs e)
        {
            RequestNavigateToDevicePoints?.Invoke();
        }

        // ===================== IRefreshable ====================

        public void RefreshLanguage()
        {
            // 所有文字通过 DynamicResource 自动刷新
        }
    }
}
