using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WeijingControl.Core.Ets;
using WeijingControl.Core.Models;

namespace KnxDebugger.ViewModels
{
    /// <summary>
    /// ETS 导入向导 ViewModel — 管理4步导入流程的状态和命令。
    /// 使用 CommunityToolkit.Mvvm 的 Source Generator 模式。
    /// </summary>
    public partial class EtsImportViewModel : ObservableObject
    {
        // ═══════════════════════════════════════════════════════════════
        // 步骤管理
        // ═══════════════════════════════════════════════════════════════

        /// <summary>当前步骤（1-4）</summary>
        [ObservableProperty]
        private int _currentStep = 1;

        // ═══════════════════════════════════════════════════════════════
        // 文件选择
        // ═══════════════════════════════════════════════════════════════

        /// <summary>已选文件路径</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(NextCommand))]
        private string _filePath = string.Empty;

        /// <summary>knxkeys 解密密码</summary>
        [ObservableProperty]
        private string _keysPassword = string.Empty;

        // ═══════════════════════════════════════════════════════════════
        // 解析结果
        // ═══════════════════════════════════════════════════════════════

        /// <summary>ETS 项目解析数据</summary>
        [ObservableProperty]
        private EtsProjectData? _etsProjectData;

        /// <summary>转换后的设备点位列表</summary>
        [ObservableProperty]
        private ObservableCollection<DevicePoint> _devicePoints = new();

        // ═══════════════════════════════════════════════════════════════
        // 导入配置
        // ═══════════════════════════════════════════════════════════════

        /// <summary>选中的网关 ID</summary>
        [ObservableProperty]
        private string _selectedGatewayId = string.Empty;

        /// <summary>位置前缀</summary>
        [ObservableProperty]
        private string _locationPrefix = string.Empty;

        /// <summary>冲突处理策略（0=覆盖, 1=跳过, 2=合并）</summary>
        [ObservableProperty]
        private int _conflictStrategy = 0;

        // ═══════════════════════════════════════════════════════════════
        // 导入进度
        // ═══════════════════════════════════════════════════════════════

        /// <summary>导入进度（0-100）</summary>
        [ObservableProperty]
        private double _importProgress;

        /// <summary>导入状态文本</summary>
        [ObservableProperty]
        private string _importStatusText = string.Empty;

        /// <summary>成功数量</summary>
        [ObservableProperty]
        private int _successCount;

        /// <summary>跳过数量</summary>
        [ObservableProperty]
        private int _skipCount;

        /// <summary>失败数量</summary>
        [ObservableProperty]
        private int _failCount;

        /// <summary>是否正在导入</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(NextCommand))]
        [NotifyCanExecuteChangedFor(nameof(PreviousCommand))]
        private bool _isImporting;

        // ═══════════════════════════════════════════════════════════════
        // Commands
        // ═══════════════════════════════════════════════════════════════

        /// <summary>浏览文件</summary>
        [RelayCommand]
        private void BrowseFile()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "ETS Project (*.knxproj)|*.knxproj|ETS Keys (*.knxkeys)|*.knxkeys|All files (*.*)|*.*"
            };

            if (dialog.ShowDialog() == true)
            {
                FilePath = dialog.FileName;
            }
        }

        /// <summary>下一步</summary>
        [RelayCommand(CanExecute = nameof(CanNext))]
        private async Task NextAsync()
        {
            if (CurrentStep < 4)
            {
                CurrentStep++;
            }
        }

        /// <summary>上一步</summary>
        [RelayCommand(CanExecute = nameof(CanPrevious))]
        private void Previous()
        {
            if (CurrentStep > 1)
                CurrentStep--;
        }

        /// <summary>取消</summary>
        [RelayCommand]
        private void Cancel()
        {
            CurrentStep = 1;
            FilePath = string.Empty;
            KeysPassword = string.Empty;
            EtsProjectData = null;
            DevicePoints.Clear();
            ImportProgress = 0;
            SuccessCount = 0;
            SkipCount = 0;
            FailCount = 0;
        }

        // ═══════════════════════════════════════════════════════════════
        // 辅助
        // ═══════════════════════════════════════════════════════════════

        private bool CanNext()
        {
            if (IsImporting) return false;
            if (CurrentStep == 1) return !string.IsNullOrEmpty(FilePath);
            return CurrentStep < 4;
        }

        private bool CanPrevious()
        {
            return !IsImporting && CurrentStep > 1;
        }
    }
}
