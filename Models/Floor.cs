using System;
using System.ComponentModel;
using Newtonsoft.Json;

namespace KnxDebugger.Models
{
    /// <summary>
    /// 楼层实体 —— 归属于某个 Area，例如：1F、2F、B1。
    /// </summary>
    public class Floor : INotifyPropertyChanged
    {
        private string _id = Guid.NewGuid().ToString();
        private string _areaId = string.Empty;
        private string _name = string.Empty;
        private int _levelIndex = 0;
        private int _orderIndex = 0;

        /// <summary>唯一 ID</summary>
        [JsonProperty("id")]
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        /// <summary>所属区域 ID</summary>
        [JsonProperty("areaId")]
        public string AreaId
        {
            get => _areaId;
            set { _areaId = value; OnPropertyChanged(nameof(AreaId)); }
        }

        /// <summary>楼层名称，例如 "1F"</summary>
        [JsonProperty("name")]
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        /// <summary>楼层序号（-1 = B1，1 = 1F，可用于排序）</summary>
        [JsonProperty("levelIndex")]
        public int LevelIndex
        {
            get => _levelIndex;
            set { _levelIndex = value; OnPropertyChanged(nameof(LevelIndex)); }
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
