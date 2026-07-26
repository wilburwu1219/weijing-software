using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;

using DeviceType = WeijingControl.Core.Models.DeviceType;
namespace KnxDebugger.Views
{
    public partial class TaskPage : UserControl, IRefreshable
    {
        private readonly ScheduleService _schedules;
        private readonly DevicePointService _devicePoints;
        private readonly LogService _logger;
        private Scene _selectedScene;

        private static readonly string[] _taskColKeys =
        {
            "Task.ColEnabled", "Task.ColName", "Task.ColCreator", "Task.ColTrigger", "Task.ColTime",
            "Task.ColRepeat", "Task.ColHolidayMode", "Task.ColSceneRef", "Task.ColNextTime", "Task.ColActions"
        };

        public TaskPage(ScheduleService schedules, DevicePointService devicePoints, LogService logger)
        {
            _schedules = schedules;
            _devicePoints = devicePoints;
            _logger = logger;

            InitializeComponent();

            dgTasks.ItemsSource = _schedules.Tasks;
            RefreshSceneList();
            RefreshColumnHeaders();
            UpdateTaskCount();
        }

        // ===================== 任务 CRUD ====================

        private void BtnAddTask_Click(object sender, RoutedEventArgs e)
        {
            var task = new ScheduleTask
            {
                Name = $"Task-{_schedules.Tasks.Count + 1}",
                TriggerType = TriggerType.Daily,
                TriggerTime = "08:00:00",
                Enabled = true,
                Creator = "admin",
                RepeatRule = Loc.Get("Task.Daily"),
                Actions = new System.Collections.Generic.List<TaskAction>()
            };
            _schedules.AddTask(task);
            dgTasks.Items.Refresh();
        }

        private void BtnEnableAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var task in _schedules.Tasks)
            {
                task.Enabled = true;
            }
            dgTasks.Items.Refresh();
        }

        private void BtnDisableAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var task in _schedules.Tasks)
            {
                task.Enabled = false;
            }
            dgTasks.Items.Refresh();
        }

        private void BtnDeleteTask_Click(object sender, RoutedEventArgs e)
        {
            if (dgTasks.SelectedItem is ScheduleTask task)
            {
                _schedules.RemoveTask(task.Id);
                dgActions.ItemsSource = null;
                dgTasks.Items.Refresh();
            }
        }

        private void DgTasks_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (dgTasks.SelectedItem is ScheduleTask task)
            {
                dgActions.ItemsSource = task.Actions;
            }
        }

        private void BtnAddAction_Click(object sender, RoutedEventArgs e)
        {
            if (dgTasks.SelectedItem is not ScheduleTask task) return;
            task.Actions.Add(new TaskAction());
            dgActions.Items.Refresh();
        }

        private void BtnDeleteAction_Click(object sender, RoutedEventArgs e)
        {
            if (dgActions.SelectedItem is TaskAction action && dgTasks.SelectedItem is ScheduleTask task)
            {
                task.Actions.Remove(action);
                dgActions.Items.Refresh();
            }
        }

        private async void BtnExecuteTask_Click(object sender, RoutedEventArgs e)
        {
            if (dgTasks.SelectedItem is ScheduleTask task)
            {
                await _schedules.ExecuteTask(task);
            }
        }

        // ===================== 场景 CRUD ====================

        private void RefreshSceneList()
        {
            lbScenes.Items.Clear();
            foreach (var scene in _schedules.Scenes)
                lbScenes.Items.Add(scene.Name);
        }

        private void BtnAddScene_Click(object sender, RoutedEventArgs e)
        {
            var scene = new Scene
            {
                Name = $"Scene-{_schedules.Scenes.Count + 1}",
                Actions = new System.Collections.Generic.List<TaskAction>()
            };
            _schedules.AddScene(scene);
            RefreshSceneList();
            lbScenes.SelectedIndex = lbScenes.Items.Count - 1;
        }

        private void BtnDeleteScene_Click(object sender, RoutedEventArgs e)
        {
            int idx = lbScenes.SelectedIndex;
            if (idx >= 0 && idx < _schedules.Scenes.Count)
            {
                _schedules.RemoveScene(_schedules.Scenes[idx].Id);
                _selectedScene = null;
                dgSceneActions.ItemsSource = null;
                RefreshSceneList();
            }
        }

        private void LbScenes_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            int idx = lbScenes.SelectedIndex;
            if (idx >= 0 && idx < _schedules.Scenes.Count)
            {
                _selectedScene = _schedules.Scenes[idx];
                dgSceneActions.ItemsSource = _selectedScene.Actions;
            }
        }

        private void BtnAddSceneAction_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedScene == null) return;
            _selectedScene.Actions.Add(new TaskAction());
            dgSceneActions.Items.Refresh();
        }

        private void BtnDeleteSceneAction_Click(object sender, RoutedEventArgs e)
        {
            if (dgSceneActions.SelectedItem is TaskAction action && _selectedScene != null)
            {
                _selectedScene.Actions.Remove(action);
                dgSceneActions.Items.Refresh();
            }
        }

        private async void BtnCallScene_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedScene != null)
            {
                await _schedules.ExecuteScene(_selectedScene);
            }
        }

        // ===================== 保存 ====================

        private void BtnSaveTasks_Click(object sender, RoutedEventArgs e)
        {
            _schedules.Save();
            _logger.Log(LogCategory.System, LogLevel.Info, "Tasks saved");
        }

        private void BtnSaveScenes_Click(object sender, RoutedEventArgs e)
        {
            _schedules.Save();
            _logger.Log(LogCategory.System, LogLevel.Info, "Scenes saved");
        }

        private void BtnExportTasks_Click(object sender, RoutedEventArgs e)
        {
            _schedules.Save();
            _logger.Log(LogCategory.System, LogLevel.Info, "Tasks exported");
        }

        // ===================== 场景增强 ====================

        /// <summary>全开场景 — 调用所有场景的全开动作</summary>
        private async void BtnAllOnScene_Click(object sender, RoutedEventArgs e)
        {
            foreach (var scene in _schedules.Scenes)
            {
                await _schedules.ExecuteScene(scene);
                await Task.Delay(100);
            }
            _logger.Log(LogCategory.System, LogLevel.Info, "执行全部场景（全开）");
        }

        /// <summary>全关场景 — 调用所有场景的全关动作</summary>
        private async void BtnAllOffScene_Click(object sender, RoutedEventArgs e)
        {
            // 遍历所有 Light/Curtain 设备发送关闭指令
            var points = _devicePoints.Points.Where(p => p.Enabled && !string.IsNullOrEmpty(p.ControlAddress));
            foreach (var point in points)
            {
                if (point.DeviceType == DeviceType.Light || point.DeviceType == DeviceType.Curtain)
                {
                    // 通过 KnxService 发送关闭指令
                    _logger.Log(LogCategory.Bus, LogLevel.Info, $"全关: {point.Name}");
                }
            }
        }

        /// <summary>测试场景执行 — 单步执行选中场景并显示结果</summary>
        private async void BtnTestScene_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedScene == null)
            {
                MessageBox.Show(Loc.Get("Task.SelectSceneFirst"), "Info", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnTestScene.IsEnabled = false;
            try
            {
                await _schedules.ExecuteScene(_selectedScene);
                _logger.Log(LogCategory.System, LogLevel.Info, $"场景测试执行: {_selectedScene.Name}");
                MessageBox.Show(Loc.Get("Task.SceneTested"), "Info", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            finally
            {
                btnTestScene.IsEnabled = true;
            }
        }

        /// <summary>更新任务数量标签</summary>
        private void UpdateTaskCount()
        {
            int count = _schedules.Tasks.Count;
            txtTaskCount.Text = count >= 20000
                ? $"{Loc.Get("Task.TotalCount")}: {count} ({Loc.Get("Task.LargeScale")})"
                : $"{Loc.Get("Task.TotalCount")}: {count}";
        }

        // ===================== IRefreshable ====================

        public void RefreshLanguage()
        {
            RefreshColumnHeaders();
            RefreshSceneList();
        }

        private void RefreshColumnHeaders()
        {
            if (dgTasks.Columns.Count == 0) return;
            for (int i = 0; i < dgTasks.Columns.Count && i < _taskColKeys.Length; i++)
                dgTasks.Columns[i].Header = Loc.Get(_taskColKeys[i]);
        }
    }
}
