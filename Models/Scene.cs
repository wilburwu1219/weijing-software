using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace KnxDebugger.Models
{
    /// <summary>
    /// 场景模型 — 一组设备控制动作的集合，支持一键调用。
    /// 实现 INotifyPropertyChanged 以支持 UI 绑定。
    /// </summary>
    public class Scene : INotifyPropertyChanged
    {
        private string _id = Guid.NewGuid().ToString();
        private string _name = string.Empty;
        private List<TaskAction> _actions = new List<TaskAction>();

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

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
