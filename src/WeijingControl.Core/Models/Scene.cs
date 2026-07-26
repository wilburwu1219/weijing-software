using System;
using System.Collections.Generic;
using System.ComponentModel;
using WeijingControl.Core.Models.Enums;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// 场景模型 — 一组设备控制动作的集合，支持一键调用。
    /// 扩展字段支持触发来源追踪、启用控制和创建审计。
    /// </summary>
    public class Scene : INotifyPropertyChanged
    {
        private string _id = Guid.NewGuid().ToString();
        private string _name = string.Empty;
        private List<TaskAction> _actions = new List<TaskAction>();

        // === 扩展字段（v3 新增） ===
        private string _description = string.Empty;
        private SceneTriggerSource _triggerSource = SceneTriggerSource.Manual;
        private bool _enabled = true;
        private string _creator = "admin";
        private DateTime _createdAt = DateTime.UtcNow;

        /// <summary>唯一标识（GUID）</summary>
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        /// <summary>场景名称</summary>
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        /// <summary>关联的动作列表</summary>
        public List<TaskAction> Actions
        {
            get => _actions;
            set { _actions = value; OnPropertyChanged(nameof(Actions)); }
        }

        /// <summary>场景描述</summary>
        public string Description
        {
            get => _description;
            set { _description = value; OnPropertyChanged(nameof(Description)); }
        }

        /// <summary>触发来源（默认 Manual）</summary>
        public SceneTriggerSource TriggerSource
        {
            get => _triggerSource;
            set { _triggerSource = value; OnPropertyChanged(nameof(TriggerSource)); }
        }

        /// <summary>是否启用</summary>
        public bool Enabled
        {
            get => _enabled;
            set { _enabled = value; OnPropertyChanged(nameof(Enabled)); }
        }

        /// <summary>创建者</summary>
        public string Creator
        {
            get => _creator;
            set { _creator = value; OnPropertyChanged(nameof(Creator)); }
        }

        /// <summary>创建时间（UTC）</summary>
        public DateTime CreatedAt
        {
            get => _createdAt;
            set { _createdAt = value; OnPropertyChanged(nameof(CreatedAt)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
