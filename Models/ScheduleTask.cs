using System;
using System.Collections.Generic;
using System.ComponentModel;
using Newtonsoft.Json;

namespace KnxDebugger.Models
{
    /// <summary>
    /// 定时任务触发类型
    /// </summary>
    public enum TriggerType
    {
        /// <summary>每日指定时间触发</summary>
        Daily,
        /// <summary>每周指定星期和时间触发</summary>
        Weekly,
        /// <summary>指定日期时间触发一次</summary>
        Once
    }

    /// <summary>
    /// 任务/场景动作 — 描述对某个设备点位的控制操作
    /// </summary>
    public class TaskAction
    {
        /// <summary>关联设备点位 ID</summary>
        public string PointId { get; set; } = string.Empty;

        /// <summary>设备点位名称（冗余显示用）</summary>
        public string PointName { get; set; } = string.Empty;

        /// <summary>目标值</summary>
        public string TargetValue { get; set; } = string.Empty;
    }

    /// <summary>
    /// 定时任务模型 — 支持每日/每周/指定日期触发，关联多个设备控制动作。
    /// 实现 INotifyPropertyChanged 以支持 UI 绑定。
    /// </summary>
    public class ScheduleTask : INotifyPropertyChanged
    {
        private string _id = Guid.NewGuid().ToString();
        private string _name = string.Empty;
        private TriggerType _triggerType = TriggerType.Daily;
        private string _triggerTime = "08:00:00";
        private int[] _weekdays = Array.Empty<int>();
        private bool _enabled = true;
        private List<TaskAction> _actions = new List<TaskAction>();
        private string _nextTriggerTime = string.Empty;
        private string _creator = "admin";
        private string _repeatRule = string.Empty;

        /// <summary>唯一标识（GUID）</summary>
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        /// <summary>任务名称</summary>
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        /// <summary>触发类型</summary>
        public TriggerType TriggerType
        {
            get => _triggerType;
            set { _triggerType = value; OnPropertyChanged(nameof(TriggerType)); }
        }

        /// <summary>触发时间：Daily/Weekly 为 "HH:mm:ss"，Once 为 "yyyy-MM-dd HH:mm:ss"</summary>
        public string TriggerTime
        {
            get => _triggerTime;
            set { _triggerTime = value; OnPropertyChanged(nameof(TriggerTime)); }
        }

        /// <summary>Weekly 时生效：星期几数组（0=周日, 1=周一, ..., 6=周六）</summary>
        public int[] Weekdays
        {
            get => _weekdays;
            set { _weekdays = value; OnPropertyChanged(nameof(Weekdays)); }
        }

        /// <summary>是否启用</summary>
        public bool Enabled
        {
            get => _enabled;
            set { _enabled = value; OnPropertyChanged(nameof(Enabled)); }
        }

        /// <summary>关联的动作列表</summary>
        public List<TaskAction> Actions
        {
            get => _actions;
            set { _actions = value; OnPropertyChanged(nameof(Actions)); }
        }

        /// <summary>下次触发时间（运行时计算，不持久化）</summary>
        [JsonIgnore]
        public string NextTriggerTime
        {
            get => _nextTriggerTime;
            set { _nextTriggerTime = value; OnPropertyChanged(nameof(NextTriggerTime)); }
        }

        /// <summary>创建者</summary>
        public string Creator
        {
            get => _creator;
            set { _creator = value; OnPropertyChanged(nameof(Creator)); }
        }

        /// <summary>重复规则描述（如 "每日", "每周一", "仅一次" 等）</summary>
        public string RepeatRule
        {
            get => _repeatRule;
            set { _repeatRule = value; OnPropertyChanged(nameof(RepeatRule)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
