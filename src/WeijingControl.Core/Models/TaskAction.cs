using System.ComponentModel;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// 任务/场景动作 — 描述对某个设备点位的控制操作。
    /// 独立文件，被 ScheduleTask 和 Scene 共用。
    /// </summary>
    public class TaskAction : INotifyPropertyChanged
    {
        private string _pointId = string.Empty;
        private string _pointName = string.Empty;
        private string _targetValue = string.Empty;
        private int _sortOrder = 0;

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

        /// <summary>执行顺序（升序排列，0 表示最先执行）</summary>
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
