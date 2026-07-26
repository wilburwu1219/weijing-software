using System;
using System.ComponentModel;
using Newtonsoft.Json;

namespace KnxDebugger.Models
{
    /// <summary>
    /// 房间实体 —— 挂靠到某个 Area，可选归属于某个 Floor。
    /// FloorId 为空表示直挂 Area（例如户外/园区级空间）。
    /// </summary>
    public class Room : INotifyPropertyChanged
    {
        private string _id = Guid.NewGuid().ToString();
        private string _areaId = string.Empty;
        private string _floorId = null;
        private string _name = string.Empty;
        private string _code = string.Empty;
        private double _areaM2 = 0.0;
        private string _description = string.Empty;
        private int _orderIndex = 0;

        /// <summary>唯一 ID</summary>
        [JsonProperty("id")]
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        /// <summary>所属区域 ID（必填）</summary>
        [JsonProperty("areaId")]
        public string AreaId
        {
            get => _areaId;
            set { _areaId = value; OnPropertyChanged(nameof(AreaId)); }
        }

        /// <summary>所属楼层 ID（可空）</summary>
        [JsonProperty("floorId")]
        public string FloorId
        {
            get => _floorId;
            set { _floorId = value; OnPropertyChanged(nameof(FloorId)); }
        }

        /// <summary>房间名称</summary>
        [JsonProperty("name")]
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        /// <summary>房间编码（可选）</summary>
        [JsonProperty("code")]
        public string Code
        {
            get => _code;
            set { _code = value; OnPropertyChanged(nameof(Code)); }
        }

        /// <summary>面积（平方米）</summary>
        [JsonProperty("areaM2")]
        public double AreaM2
        {
            get => _areaM2;
            set { _areaM2 = value; OnPropertyChanged(nameof(AreaM2)); }
        }

        /// <summary>描述</summary>
        [JsonProperty("description")]
        public string Description
        {
            get => _description;
            set { _description = value; OnPropertyChanged(nameof(Description)); }
        }

        /// <summary>排序索引</summary>
        [JsonProperty("orderIndex")]
        public int OrderIndex
        {
            get => _orderIndex;
            set { _orderIndex = value; OnPropertyChanged(nameof(OrderIndex)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
