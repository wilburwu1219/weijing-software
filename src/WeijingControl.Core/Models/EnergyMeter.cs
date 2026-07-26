using System.ComponentModel;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// 电表配置模型 — 定义哪些设备点位用于能耗采集及其互感器变比。
    /// </summary>
    public class EnergyMeter : INotifyPropertyChanged
    {
        private string _id = System.Guid.NewGuid().ToString();
        private string _pointId = string.Empty;
        private string _meterId = string.Empty;
        private string _location = string.Empty;
        private string _deviceType = string.Empty;
        private double _transformRatio = 1.0;
        private bool _enabled = true;

        /// <summary>唯一标识（GUID）</summary>
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        /// <summary>关联设备点位 ID</summary>
        public string PointId
        {
            get => _pointId;
            set { _pointId = value; OnPropertyChanged(nameof(PointId)); }
        }

        /// <summary>电表编号（外部标识）</summary>
        public string MeterId
        {
            get => _meterId;
            set { _meterId = value; OnPropertyChanged(nameof(MeterId)); }
        }

        /// <summary>安装位置</summary>
        public string Location
        {
            get => _location;
            set { _location = value; OnPropertyChanged(nameof(Location)); }
        }

        /// <summary>设备类型</summary>
        public string DeviceType
        {
            get => _deviceType;
            set { _deviceType = value; OnPropertyChanged(nameof(DeviceType)); }
        }

        /// <summary>互感器变比（默认 1.0，即无变比；如 150/5 则设为 30）</summary>
        public double TransformRatio
        {
            get => _transformRatio;
            set { _transformRatio = value; OnPropertyChanged(nameof(TransformRatio)); }
        }

        /// <summary>是否启用采集</summary>
        public bool Enabled
        {
            get => _enabled;
            set { _enabled = value; OnPropertyChanged(nameof(Enabled)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
