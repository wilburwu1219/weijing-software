using System;
using System.ComponentModel;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// 场景动作 — 描述场景中单个设备点位的控制操作。
    /// 支持动作间延迟和执行排序。
    /// </summary>
    public class SceneAction : INotifyPropertyChanged
    {
        private string _id = Guid.NewGuid().ToString();
        private string _sceneId = string.Empty;
        private string _pointId = string.Empty;
        private string _pointName = string.Empty;
        private string _targetValue = string.Empty;
        private int _delayMs = 0;
        private int _sortOrder = 0;

        /// <summary>唯一标识（GUID）</summary>
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        /// <summary>关联场景 ID</summary>
        public string SceneId
        {
            get => _sceneId;
            set { _sceneId = value; OnPropertyChanged(nameof(SceneId)); }
        }

        /// <summary>关联设备点位 ID</summary>
        public string PointId
        {
            get => _pointId;
            set { _pointId = value; OnPropertyChanged(nameof(PointId)); }
        }

        /// <summary>设备点位名称（冗余显示用）</summary>
        public string PointName
        {
            get => _pointName;
            set { _pointName = value; OnPropertyChanged(nameof(PointName)); }
        }

        /// <summary>目标值</summary>
        public string TargetValue
        {
            get => _targetValue;
            set { _targetValue = value; OnPropertyChanged(nameof(TargetValue)); }
        }

        /// <summary>动作间延迟（毫秒，0 表示无延迟）</summary>
        public int DelayMs
        {
            get => _delayMs;
            set { _delayMs = value; OnPropertyChanged(nameof(DelayMs)); }
        }

        /// <summary>执行顺序（升序排列）</summary>
        public int SortOrder
        {
            get => _sortOrder;
            set { _sortOrder = value; OnPropertyChanged(nameof(SortOrder)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
