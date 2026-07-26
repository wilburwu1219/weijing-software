using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Threading;
using KnxDebugger.Models;
using Newtonsoft.Json;

namespace KnxDebugger.Services
{
    /// <summary>
    /// 定时任务与场景服务 — 管理定时任务列表和场景列表，
    /// 通过 DispatcherTimer 每分钟轮询检查任务触发条件，
    /// 支持任务/场景的立即执行和 JSON 持久化。
    /// </summary>
    public class ScheduleService
    {
        private readonly KnxService _knx;
        private readonly DevicePointService _devicePoints;
        private readonly LogService _logger;
        private readonly DispatcherTimer _timer;
        private readonly string _configDir;
        private readonly string _tasksFilePath;
        private readonly string _scenesFilePath;

        private readonly List<ScheduleTask> _tasks = new List<ScheduleTask>();
        private readonly List<Scene> _scenes = new List<Scene>();

        /// <summary>定时任务列表</summary>
        public List<ScheduleTask> Tasks => _tasks;

        /// <summary>场景列表</summary>
        public List<Scene> Scenes => _scenes;

        /// <summary>任务触发事件</summary>
        public event Action<ScheduleTask> TaskTriggered;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="knx">KNX 总线服务</param>
        /// <param name="devicePoints">设备点位服务</param>
        /// <param name="logger">日志服务</param>
        public ScheduleService(KnxService knx, DevicePointService devicePoints, LogService logger)
        {
            _knx = knx;
            _devicePoints = devicePoints;
            _logger = logger;

            _configDir = ConfigPaths.ConfigDir;
            _tasksFilePath = ConfigPaths.TasksJson;
            _scenesFilePath = ConfigPaths.ScenesJson;

            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMinutes(1)
            };
            _timer.Tick += OnTimerTick;
        }

        // ===================== 任务 CRUD =====================

        /// <summary>添加定时任务</summary>
        public void AddTask(ScheduleTask task)
        {
            if (task == null) return;
            if (string.IsNullOrEmpty(task.Id))
                task.Id = Guid.NewGuid().ToString();
            _tasks.Add(task);
        }

        /// <summary>删除定时任务</summary>
        public void RemoveTask(string id)
        {
            var task = _tasks.FirstOrDefault(t => t.Id == id);
            if (task != null)
                _tasks.Remove(task);
        }

        // ===================== 场景 CRUD =====================

        /// <summary>添加场景</summary>
        public void AddScene(Scene scene)
        {
            if (scene == null) return;
            if (string.IsNullOrEmpty(scene.Id))
                scene.Id = Guid.NewGuid().ToString();
            _scenes.Add(scene);
        }

        /// <summary>删除场景</summary>
        public void RemoveScene(string id)
        {
            var scene = _scenes.FirstOrDefault(s => s.Id == id);
            if (scene != null)
                _scenes.Remove(scene);
        }

        // ===================== 执行 =====================

        /// <summary>立即执行定时任务</summary>
        public async Task ExecuteTask(ScheduleTask task)
        {
            if (task == null || task.Actions == null) return;

            _logger.Log(LogCategory.System, LogLevel.Info,
                Loc.GetText("Log.System.TaskExecuted", task.Name));

            foreach (var action in task.Actions)
            {
                var point = _devicePoints.GetById(action.PointId);
                if (point == null || string.IsNullOrEmpty(point.ControlAddress)) continue;

                await _knx.WriteGroupValue(point.ControlAddress, action.TargetValue, point.DptType);
                await Task.Delay(50);
            }
        }

        /// <summary>执行场景（一键调用）</summary>
        public async Task ExecuteScene(Scene scene)
        {
            if (scene == null || scene.Actions == null) return;

            _logger.Log(LogCategory.System, LogLevel.Info,
                Loc.GetText("Log.System.SceneCalled", scene.Name));

            foreach (var action in scene.Actions)
            {
                var point = _devicePoints.GetById(action.PointId);
                if (point == null || string.IsNullOrEmpty(point.ControlAddress)) continue;

                await _knx.WriteGroupValue(point.ControlAddress, action.TargetValue, point.DptType);
                await Task.Delay(50);
            }
        }

        /// <summary>获取任务的下次触发时间</summary>
        public string GetNextTriggerTime(ScheduleTask task)
        {
            if (task == null || !task.Enabled) return string.Empty;

            DateTime now = DateTime.Now;
            string timeStr = task.TriggerTime ?? "00:00:00";

            switch (task.TriggerType)
            {
                case TriggerType.Daily:
                    if (TimeSpan.TryParse(timeStr, out var dailyTime))
                    {
                        DateTime next = now.Date.Add(dailyTime);
                        if (next <= now) next = next.AddDays(1);
                        return next.ToString("yyyy-MM-dd HH:mm:ss");
                    }
                    break;

                case TriggerType.Weekly:
                    if (TimeSpan.TryParse(timeStr, out var weeklyTime) && task.Weekdays != null && task.Weekdays.Length > 0)
                    {
                        for (int i = 0; i <= 7; i++)
                        {
                            DateTime candidate = now.Date.AddDays(i).Add(weeklyTime);
                            if (candidate <= now) continue;
                            int dayOfWeek = (int)candidate.DayOfWeek;
                            if (task.Weekdays.Contains(dayOfWeek))
                                return candidate.ToString("yyyy-MM-dd HH:mm:ss");
                        }
                    }
                    break;

                case TriggerType.Once:
                    if (DateTime.TryParse(timeStr, out var onceTime))
                    {
                        if (onceTime > now)
                            return onceTime.ToString("yyyy-MM-dd HH:mm:ss");
                    }
                    break;
            }

            return string.Empty;
        }

        // ===================== 定时器 =====================

        /// <summary>启动定时器</summary>
        public void Start()
        {
            _timer.Start();
        }

        /// <summary>停止定时器</summary>
        public void Stop()
        {
            _timer.Stop();
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            DateTime now = DateTime.Now;
            var enabledTasks = _tasks.Where(t => t.Enabled).ToList();

            foreach (var task in enabledTasks)
            {
                if (ShouldTrigger(task, now))
                {
                    _logger.Log(LogCategory.System, LogLevel.Info,
                        Loc.GetText("Log.System.ScheduleTriggered", task.Name));
                    TaskTriggered?.Invoke(task);

                    // 异步执行任务动作
                    _ = ExecuteTask(task);

                    // Once 类型触发后自动禁用
                    if (task.TriggerType == TriggerType.Once)
                    {
                        task.Enabled = false;
                    }
                }

                // 更新下次触发时间
                task.NextTriggerTime = GetNextTriggerTime(task);
            }
        }

        /// <summary>检查任务是否在当前时间触发</summary>
        private bool ShouldTrigger(ScheduleTask task, DateTime now)
        {
            string timeStr = task.TriggerTime ?? string.Empty;

            switch (task.TriggerType)
            {
                case TriggerType.Daily:
                    if (TimeSpan.TryParse(timeStr, out var dailyTime))
                    {
                        return now.TimeOfDay.Hours == dailyTime.Hours &&
                               now.TimeOfDay.Minutes == dailyTime.Minutes;
                    }
                    break;

                case TriggerType.Weekly:
                    if (TimeSpan.TryParse(timeStr, out var weeklyTime) && task.Weekdays != null)
                    {
                        int dayOfWeek = (int)now.DayOfWeek;
                        if (task.Weekdays.Contains(dayOfWeek))
                        {
                            return now.TimeOfDay.Hours == weeklyTime.Hours &&
                                   now.TimeOfDay.Minutes == weeklyTime.Minutes;
                        }
                    }
                    break;

                case TriggerType.Once:
                    if (DateTime.TryParse(timeStr, out var onceTime))
                    {
                        return now.Year == onceTime.Year &&
                               now.Month == onceTime.Month &&
                               now.Day == onceTime.Day &&
                               now.Hour == onceTime.Hour &&
                               now.Minute == onceTime.Minute;
                    }
                    break;
            }

            return false;
        }

        // ===================== 持久化 =====================

        /// <summary>从 JSON 文件加载任务和场景</summary>
        public void Load()
        {
            try
            {
                if (File.Exists(_tasksFilePath))
                {
                    string json = File.ReadAllText(_tasksFilePath, Encoding.UTF8);
                    var tasks = JsonConvert.DeserializeObject<List<ScheduleTask>>(json);
                    if (tasks != null)
                    {
                        _tasks.Clear();
                        _tasks.AddRange(tasks);
                    }
                }

                if (File.Exists(_scenesFilePath))
                {
                    string json = File.ReadAllText(_scenesFilePath, Encoding.UTF8);
                    var scenes = JsonConvert.DeserializeObject<List<Scene>>(json);
                    if (scenes != null)
                    {
                        _scenes.Clear();
                        _scenes.AddRange(scenes);
                    }
                }
            }
            catch (Exception ex)
            {
                App.WriteLog($"[ScheduleService.Load] {ex.Message}");
            }
        }

        /// <summary>保存任务和场景到 JSON 文件</summary>
        public void Save()
        {
            try
            {
                Directory.CreateDirectory(_configDir);
                string tasksJson = JsonConvert.SerializeObject(_tasks, Formatting.Indented);
                File.WriteAllText(_tasksFilePath, tasksJson, Encoding.UTF8);

                string scenesJson = JsonConvert.SerializeObject(_scenes, Formatting.Indented);
                File.WriteAllText(_scenesFilePath, scenesJson, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                App.WriteLog($"[ScheduleService.Save] {ex.Message}");
            }
        }
    }
}
