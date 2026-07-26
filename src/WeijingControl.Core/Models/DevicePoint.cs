using System;
using System.Collections.Generic;
using System.ComponentModel;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// 设备点位模型 — 表示一个 KNX 设备的控制配置和运行时状态。
    /// 实现 INotifyPropertyChanged 以支持 WPF UI 双向绑定和实时状态刷新。
    /// 扩展字段支持多网关关联、ETS 导入标识、位置路径、值范围约束和元数据。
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

        // === 扩展字段（v3 新增） ===
        private string _locationPath = string.Empty;
        private string _gatewayId = string.Empty;
        private string _etsDeviceId = string.Empty;
        private string _unit = string.Empty;
        private double? _minValue = null;
        private double? _maxValue = null;
        private Dictionary<string, string> _metadata = new Dictionary<string, string>();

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

        /// <summary>所属楼层 ID（可空）</summary>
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

        // === 扩展字段（v3 新增） ===

        /// <summary>位置路径，如 "Building1/Floor2/Room3"（斜杠分隔层级）</summary>
        public string LocationPath
        {
            get => _locationPath;
            set { _locationPath = value; OnPropertyChanged(nameof(LocationPath)); }
        }

        /// <summary>关联网关 ID（GUID 字符串，空表示使用默认网关）</summary>
        public string GatewayId
        {
            get => _gatewayId;
            set { _gatewayId = value; OnPropertyChanged(nameof(GatewayId)); }
        }

        /// <summary>ETS 导入的设备标识（来自 .knxproj 解析）</summary>
        public string EtsDeviceId
        {
            get => _etsDeviceId;
            set { _etsDeviceId = value; OnPropertyChanged(nameof(EtsDeviceId)); }
        }

        /// <summary>值单位，如 "%"、"°C"、"lux"</summary>
        public string Unit
        {
            get => _unit;
            set { _unit = value; OnPropertyChanged(nameof(Unit)); }
        }

        /// <summary>值范围下限（可空，用于 UI 校验和值域约束）</summary>
        public double? MinValue
        {
            get => _minValue;
            set { _minValue = value; OnPropertyChanged(nameof(MinValue)); }
        }

        /// <summary>值范围上限（可空）</summary>
        public double? MaxValue
        {
            get => _maxValue;
            set { _maxValue = value; OnPropertyChanged(nameof(MaxValue)); }
        }

        /// <summary>
        /// 元数据字典 — 存储额外信息（安装位置备注、设备型号、厂商等）。
        /// 持久化时序列化为 JSON 存入 metadata_json 列。
        /// </summary>
        public Dictionary<string, string> Metadata
        {
            get => _metadata;
            set { _metadata = value ?? new Dictionary<string, string>(); OnPropertyChanged(nameof(Metadata)); }
        }

        /// <summary>
        /// 获取 Metadata 的 JSON 字符串表示（用于 SQLite 持久化）。
        /// </summary>
        /// <returns>JSON 字符串，空字典返回 "{}"。</returns>
        public string GetMetadataJson()
        {
            return _metadata.Count > 0
                ? JsonConvert.SerializeObject(_metadata)
                : "{}";
        }

        /// <summary>
        /// 从 JSON 字符串设置 Metadata。
        /// </summary>
        /// <param name="json">JSON 格式的元数据字符串。</param>
        public void SetMetadataJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                _metadata = new Dictionary<string, string>();
            }
            else
            {
                try
                {
                    _metadata = JsonConvert.DeserializeObject<Dictionary<string, string>>(json)
                                ?? new Dictionary<string, string>();
                }
                catch
                {
                    _metadata = new Dictionary<string, string>();
                }
            }
            OnPropertyChanged(nameof(Metadata));
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
