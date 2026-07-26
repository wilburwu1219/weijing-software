using System;
using System.ComponentModel;
using Newtonsoft.Json;
using WeijingControl.Core.Models;

namespace KnxDebugger.Models
{
    /// <summary>
    /// 设备点位模型 — 表示一个 KNX 设备的控制配置和运行时状态。
    /// 实现 INotifyPropertyChanged 以支持 UI 双向绑定和实时状态刷新。
    /// </summary>
    public class DevicePoint : INotifyPropertyChanged
    {
        private string _id = Guid.NewGuid().ToString();
        private string _name = string.Empty;
        private DeviceType _deviceType = DeviceType.Light;
        private string _controlAddress = string.Empty;
        private string _statusAddress = string.Empty;
        private string _dptType = "DPT 1.001 (Switch)";
        private string _area = string.Empty;
        private string _room = string.Empty;
        private string _floorId = null;
        private bool _enabled = true;
        private string _currentValue = string.Empty;

        /// <summary>唯一标识（GUID）</summary>
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        /// <summary>设备名称</summary>
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        /// <summary>设备类型</summary>
        public DeviceType DeviceType
        {
            get => _deviceType;
            set { _deviceType = value; OnPropertyChanged(nameof(DeviceType)); }
        }

        /// <summary>控制组地址，如 "1/1/1"</summary>
        public string ControlAddress
        {
            get => _controlAddress;
            set { _controlAddress = value; OnPropertyChanged(nameof(ControlAddress)); }
        }

        /// <summary>状态组地址（可空，用于接收设备状态反馈）</summary>
        public string StatusAddress
        {
            get => _statusAddress;
            set { _statusAddress = value; OnPropertyChanged(nameof(StatusAddress)); }
        }

        /// <summary>DPT 类型，如 "DPT 1.001 (Switch)"</summary>
        public string DptType
        {
            get => _dptType;
            set { _dptType = value; OnPropertyChanged(nameof(DptType)); }
        }

        /// <summary>所属区域</summary>
        public string Area
        {
            get => _area;
            set { _area = value; OnPropertyChanged(nameof(Area)); }
        }

        /// <summary>所属房间</summary>
        public string Room
        {
            get => _room;
            set { _room = value; OnPropertyChanged(nameof(Room)); }
        }

        /// <summary>所属楼层 ID（可空，P0 阶段用于空间三级模型的向上关联）</summary>
        [JsonProperty("floorId", NullValueHandling = NullValueHandling.Ignore)]
        public string FloorId
        {
            get => _floorId;
            set { _floorId = value; OnPropertyChanged(nameof(FloorId)); }
        }

        /// <summary>是否启用</summary>
        public bool Enabled
        {
            get => _enabled;
            set { _enabled = value; OnPropertyChanged(nameof(Enabled)); }
        }

        /// <summary>当前值（运行时状态，不持久化）</summary>
        [JsonIgnore]
        public string CurrentValue
        {
            get => _currentValue;
            set { _currentValue = value; OnPropertyChanged(nameof(CurrentValue)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
