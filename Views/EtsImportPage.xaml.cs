using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;
using WeijingControl.Core.Ets;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models;
using WeijingControl.Core.Storage.SQLite.Repositories;
using DevicePoint = KnxDebugger.Models.DevicePoint;
using DeviceType = WeijingControl.Core.Models.DeviceType;

namespace KnxDebugger.Views
{
    /// <summary>
    /// ETS 导入向导页面 — 4 步导入流程。
    /// Step1: 选择 .knxproj/.knxkeys 文件
    /// Step2: 解析预览（建筑结构 + 组地址表格）
    /// Step3: 导入配置（网关选择 + 位置映射 + 冲突策略）
    /// Step4: 导入进度和结果统计
    /// </summary>
    public partial class EtsImportPage : UserControl, IRefreshable
    {
        private readonly KnxprojParser _knxprojParser;
        private readonly KnxkeysParser _knxkeysParser;
        private readonly IDevicePointRepository _devicePointRepo;
        private readonly GatewayManager _gatewayManager;
        private readonly LogService _logger;

        private int _currentStep = 1;
        private string _selectedFilePath = string.Empty;
        private EtsProjectData? _projectData;
        private List<DevicePoint> _devicePoints = new();

        /// <summary>预览数据项</summary>
        public class PreviewItem
        {
            public string Address { get; set; } = "";
            public string Name { get; set; } = "";
            public string DptType { get; set; } = "";
            public string DeviceType { get; set; } = "";
        }

        public EtsImportPage(
            KnxprojParser knxprojParser,
            KnxkeysParser knxkeysParser,
            IDevicePointRepository devicePointRepo,
            GatewayManager gatewayManager,
            LogService logger)
        {
            _knxprojParser = knxprojParser ?? throw new ArgumentNullException(nameof(knxprojParser));
            _knxkeysParser = knxkeysParser ?? throw new ArgumentNullException(nameof(knxkeysParser));
            _devicePointRepo = devicePointRepo ?? throw new ArgumentNullException(nameof(devicePointRepo));
            _gatewayManager = gatewayManager ?? throw new ArgumentNullException(nameof(gatewayManager));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            InitializeComponent();
            LoadGatewayOptions();
        }

        // ===================== Step 1: 文件选择 ====================

        /// <summary>浏览文件按钮</summary>
        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = Loc.Get("Ets.SelectFile"),
                Filter = "ETS Project (*.knxproj)|*.knxproj|ETS Keys (*.knxkeys)|*.knxkeys|All files (*.*)|*.*",
                DefaultExt = ".knxproj"
            };

            if (dialog.ShowDialog() == true)
            {
                _selectedFilePath = dialog.FileName;
                txtSelectedFile.Text = $"✓ {Path.GetFileName(_selectedFilePath)}";
                btnNext.IsEnabled = true;
            }
        }

        /// <summary>拖拽放下</summary>
        private void DropArea_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files != null && files.Length > 0)
                {
                    var ext = Path.GetExtension(files[0]).ToLowerInvariant();
                    if (ext == ".knxproj" || ext == ".knxkeys")
                    {
                        _selectedFilePath = files[0];
                        txtSelectedFile.Text = $"✓ {Path.GetFileName(_selectedFilePath)}";
                        btnNext.IsEnabled = true;
                    }
                }
            }
            dropArea.BorderBrush = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x00, 0xcc, 0xff));
        }

        private void DropArea_DragOver(object sender, DragEventArgs e)
        {
            dropArea.BorderBrush = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x00, 0xcc, 0x66));
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void DropArea_DragLeave(object sender, DragEventArgs e)
        {
            dropArea.BorderBrush = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x00, 0xcc, 0xff));
        }

        // ===================== Step 2: 解析预览 ====================

        /// <summary>解析 ETS 项目文件</summary>
        private async Task ParseFileAsync()
        {
            btnNext.IsEnabled = false;
            txtImportStatus.Text = Loc.Get("Ets.Parsing");

            try
            {
                _projectData = await _knxprojParser.ParseAsync(_selectedFilePath);

                // 如果有 knxkeys 密码，尝试解析密钥
                var keysPassword = txtKeysPassword.Password;
                if (!string.IsNullOrEmpty(keysPassword) && _selectedFilePath.EndsWith(".knxkeys"))
                {
                    await _knxkeysParser.ParseAsync(_selectedFilePath, keysPassword);
                }

                // 转换为 DevicePoint 列表
                _devicePoints = ConvertToDevicePoints(_projectData);

                // 渲染预览
                RenderBuildingTree(_projectData);
                RenderPreviewGrid();
                txtImportPreview.Text = $"{Loc.Get("Ets.FoundPoints")}: {_devicePoints.Count}";
                btnNext.IsEnabled = true;
            }
            catch (Exception ex)
            {
                _logger.Log(LogCategory.System, LogLevel.Error, $"ETS 解析失败: {ex.Message}");
                MessageBox.Show($"{Loc.Get("Ets.ParseError")}: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                btnNext.IsEnabled = true;
            }
        }

        /// <summary>将 EtsProjectData 转换为 DevicePoint 列表</summary>
        private List<DevicePoint> ConvertToDevicePoints(EtsProjectData projectData)
        {
            var points = new List<DevicePoint>();

            foreach (var ga in projectData.GroupAddresses)
            {
                var point = new DevicePoint
                {
                    Id = Guid.NewGuid().ToString(),
                    Name = ga.Name,
                    ControlAddress = ga.Address,
                    StatusAddress = ga.Address,
                    DptType = ga.DptType,
                    Area = projectData.Buildings?.FirstOrDefault()?.Name ?? "",
                    Room = "",
                    Enabled = true
                };

                // 根据DPST推断设备类型
                point.DeviceType = InferDeviceType(ga.DptType, ga.Name);

                points.Add(point);
            }

            return points;
        }

        /// <summary>根据 DPT 类型和名称推断设备类型</summary>
        private DeviceType InferDeviceType(string dptType, string name)
        {
            string dptLower = (dptType ?? "").ToLowerInvariant();
            string nameLower = (name ?? "").ToLowerInvariant();

            // KNX DPT 1.018 — Occupancy / Presence：人体存在传感器（须位于 1.00 之前）
            if (dptLower.Contains("1.018")) return DeviceType.Presence;
            if (dptLower.StartsWith("1.00")) return DeviceType.Light;
            if (dptLower.StartsWith("5.00")) return DeviceType.Dimmer;
            if (dptLower.StartsWith("9.00")) return DeviceType.Sensor;
            if (dptLower.StartsWith("232.6")) return DeviceType.Rgb;

            if (nameLower.Contains("灯") || nameLower.Contains("light")) return DeviceType.Light;
            if (nameLower.Contains("帘") || nameLower.Contains("curtain") || nameLower.Contains("blind"))
                return DeviceType.Curtain;
            if (nameLower.Contains("空调") || nameLower.Contains("hvac")) return DeviceType.Hvac;

            // 风机盘管温控（独立类型，原并入 Hvac）
            if (nameLower.Contains("风机盘管") || nameLower.Contains("fan coil") || nameLower.Contains("fancoil"))
                return DeviceType.FanCoil;
            // 人体存在传感器（独立类型，原并入 Sensor）
            if (nameLower.Contains("人体存在") || nameLower.Contains("存在传感器") ||
                nameLower.Contains("presence") || nameLower.Contains("occupancy"))
                return DeviceType.Presence;
            // 五合一空气质量复合传感器（独立类型，原并入 Sensor）
            if (nameLower.Contains("空气质量") || nameLower.Contains("五合一") ||
                nameLower.Contains("air quality") || nameLower.Contains("airquality"))
                return DeviceType.AirQuality;

            if (nameLower.Contains("温") || nameLower.Contains("temp")) return DeviceType.Sensor;

            return DeviceType.Sensor;
        }

        /// <summary>渲染建筑结构树</summary>
        private void RenderBuildingTree(EtsProjectData projectData)
        {
            buildingTree.Items.Clear();

            if (projectData.Buildings == null || projectData.Buildings.Count == 0)
            {
                buildingTree.Items.Add(new TreeViewItem { Header = Loc.Get("Ets.NoBuilding"), Foreground = System.Windows.Media.Brushes.Gray });
                return;
            }

            foreach (var building in projectData.Buildings)
            {
                var bNode = new TreeViewItem { Header = building.Name, IsExpanded = true };
                // 递归构建子节点（EtsBuildingStructure 使用 Children 递归结构）
                AddChildrenToTree(bNode, building);
                buildingTree.Items.Add(bNode);
            }
        }

        /// <summary>递归添加子节点到树</summary>
        private void AddChildrenToTree(TreeViewItem parentNode, EtsBuildingStructure node)
        {
            foreach (var child in node.Children ?? new List<EtsBuildingStructure>())
            {
                var childNode = new TreeViewItem { Header = child.Name, IsExpanded = true };
                AddChildrenToTree(childNode, child);
                parentNode.Items.Add(childNode);
            }
        }

        /// <summary>渲染预览表格</summary>
        private void RenderPreviewGrid()
        {
            var items = _devicePoints.Select(p => new PreviewItem
            {
                Address = p.ControlAddress,
                Name = p.Name,
                DptType = p.DptType,
                DeviceType = p.DeviceType.ToString()
            }).ToList();

            dgPreview.ItemsSource = items;
        }

        // ===================== Step 3: 导入配置 ====================

        /// <summary>加载网关选项</summary>
        private void LoadGatewayOptions()
        {
            cmbGateway.Items.Clear();
            var gateways = _gatewayManager.GetAllGateways();
            if (gateways != null)
            {
                foreach (var gw in gateways)
                {
                    cmbGateway.Items.Add($"{gw.Name} ({gw.Config?.IpAddress ?? "--"})");
                }
            }
            if (cmbGateway.Items.Count > 0)
                cmbGateway.SelectedIndex = 0;
        }

        // ===================== Step 4: 导入执行 ====================

        /// <summary>执行批量导入</summary>
        private async Task ExecuteImportAsync()
        {
            int success = 0, skip = 0, fail = 0;
            int conflictStrategy = cmbConflictStrategy.SelectedIndex;
            string locationPrefix = txtLocationPrefix.Text;
            string gatewayId = "";

            var gateways = _gatewayManager.GetAllGateways()?.ToList();
            if (gateways != null && gateways.Count > 0 && cmbGateway.SelectedIndex >= 0)
                gatewayId = gateways[cmbGateway.SelectedIndex].Id;

            importProgress.Maximum = _devicePoints.Count;
            resultPanel.Visibility = Visibility.Visible;

            // 预加载所有设备点位用于冲突检查（IDevicePointRepository 无 GetByAddressAsync 方法）
            var allExistingPoints = await _devicePointRepo.GetAllAsync();

            for (int i = 0; i < _devicePoints.Count; i++)
            {
                var point = _devicePoints[i];

                try
                {
                    // 应用位置前缀
                    if (!string.IsNullOrEmpty(locationPrefix))
                        point.Area = $"{locationPrefix}/{point.Area}";

                    // 冲突检查 — 在内存中按 ControlAddress 查找
                    var existing = allExistingPoints.FirstOrDefault(p => p.ControlAddress == point.ControlAddress);
                    if (existing != null)
                    {
                        if (conflictStrategy == 1) // Skip
                        {
                            skip++;
                            continue;
                        }
                        else if (conflictStrategy == 0) // Overwrite
                        {
                            point.Id = existing.Id;
                            await _devicePointRepo.UpdateAsync(ConvertToEntity(point, gatewayId));
                        }
                        else // Merge
                        {
                            existing.Name = point.Name;
                            existing.DptType = point.DptType;
                            await _devicePointRepo.UpdateAsync(existing);
                        }
                    }
                    else
                    {
                        await _devicePointRepo.AddAsync(ConvertToEntity(point, gatewayId));
                    }

                    success++;
                }
                catch (Exception)
                {
                    fail++;
                }

                importProgress.Value = i + 1;
                txtImportStatus.Text = $"{Loc.Get("Ets.Importing")} {i + 1}/{_devicePoints.Count}";
                await Task.Delay(10);
            }

            await _devicePointRepo.SaveChangesAsync();

            txtSuccessCount.Text = success.ToString();
            txtSkipCount.Text = skip.ToString();
            txtFailCount.Text = fail.ToString();
            txtImportStatus.Text = Loc.Get("Ets.ImportComplete");

            _logger.Log(LogCategory.System, LogLevel.Info,
                $"ETS 导入完成: 成功={success}, 跳过={skip}, 失败={fail}");
        }

        /// <summary>将 DevicePoint 转换为 DevicePointEntity</summary>
        private WeijingControl.Core.Storage.SQLite.Entities.DevicePointEntity ConvertToEntity(DevicePoint point, string gatewayId)
        {
            return new WeijingControl.Core.Storage.SQLite.Entities.DevicePointEntity
            {
                Id = point.Id,
                Name = point.Name,
                ControlAddress = point.ControlAddress,
                StatusAddress = point.StatusAddress,
                DptType = point.DptType,
                DeviceType = point.DeviceType.ToString(),
                Area = point.Area,
                Room = point.Room,
                GatewayId = gatewayId,
                Enabled = point.Enabled
            };
        }

        // ===================== 步骤导航 ====================

        private async void BtnNext_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep == 1 && !string.IsNullOrEmpty(_selectedFilePath))
            {
                ShowStep(2);
                await ParseFileAsync();
            }
            else if (_currentStep == 2)
            {
                ShowStep(3);
            }
            else if (_currentStep == 3)
            {
                ShowStep(4);
                await ExecuteImportAsync();
            }
        }

        private void BtnPrevious_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep > 1)
                ShowStep(_currentStep - 1);
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            ShowStep(1);
            _selectedFilePath = string.Empty;
            _projectData = null;
            _devicePoints.Clear();
            txtSelectedFile.Text = "";
            txtKeysPassword.Clear();
        }

        /// <summary>切换到指定步骤</summary>
        private void ShowStep(int step)
        {
            _currentStep = step;
            panelStep1.Visibility = step == 1 ? Visibility.Visible : Visibility.Collapsed;
            panelStep2.Visibility = step == 2 ? Visibility.Visible : Visibility.Collapsed;
            panelStep3.Visibility = step == 3 ? Visibility.Visible : Visibility.Collapsed;
            panelStep4.Visibility = step == 4 ? Visibility.Visible : Visibility.Collapsed;

            UpdateStepIndicators(step);
            btnPrevious.IsEnabled = step > 1;
            btnNext.Visibility = step < 4 ? Visibility.Visible : Visibility.Collapsed;
            btnNext.IsEnabled = step != 1 || !string.IsNullOrEmpty(_selectedFilePath);
        }

        /// <summary>更新步骤指示器外观</summary>
        private void UpdateStepIndicators(int activeStep)
        {
            var indicators = new[] { step1Indicator, step2Indicator, step3Indicator, step4Indicator };
            var labels = new[] { step1Label, step2Label, step3Label, step4Label };
            var activeColor = System.Windows.Media.Color.FromRgb(0x00, 0xcc, 0xff);
            var inactiveColor = System.Windows.Media.Color.FromRgb(0x22, 0x22, 0x44);
            var activeText = System.Windows.Media.Color.FromRgb(0x00, 0xcc, 0xff);
            var inactiveText = System.Windows.Media.Color.FromRgb(0x88, 0x88, 0xaa);

            for (int i = 0; i < 4; i++)
            {
                bool isActive = (i + 1) <= activeStep;
                indicators[i].Background = new System.Windows.Media.SolidColorBrush(
                    isActive ? activeColor : inactiveColor);
                var text = FindVisualChild<System.Windows.Controls.TextBlock>(indicators[i]);
                if (text != null)
                    text.Foreground = new System.Windows.Media.SolidColorBrush(
                        isActive ? System.Windows.Media.Color.FromRgb(0x0d, 0x0d, 0x1a) : inactiveText);
                labels[i].Foreground = new System.Windows.Media.SolidColorBrush(
                    isActive ? activeText : inactiveText);
            }
        }

        /// <summary>查找可视化树子元素</summary>
        private T? FindVisualChild<T>(System.Windows.DependencyObject parent) where T : System.Windows.DependencyObject
        {
            for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
                if (child is T result) return result;
                var found = FindVisualChild<T>(child);
                if (found != null) return found;
            }
            return null;
        }

        // ===================== IRefreshable ====================

        public void RefreshLanguage()
        {
            // DynamicResource 自动更新，无需手动刷新
        }
    }
}
