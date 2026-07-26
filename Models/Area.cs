using System;
using System.ComponentModel;
using Newtonsoft.Json;

namespace KnxDebugger.Models
{
    /// <summary>
    /// 区域实体 —— 空间管理的最顶级容器（例如：一号楼、二号楼、园区A区）。
    /// </summary>
    public class Area : INotifyPropertyChanged
    {
        private string _id = Guid.NewGuid().ToString();
        private string _name = string.Empty;
        private string _code = string.Empty;
        private string _description = string.Empty;
        private int _orderIndex = 0;

        /// <summary>唯一 ID</summary>
        [JsonProperty("id")]
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        /// <summary>区域名称</summary>
        [JsonProperty("name")]
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        /// <summary>区域编码（可选）</summary>
        [JsonProperty("code")]
        public string Code
        {
            get => _code;
            set { _code = value; OnPropertyChanged(nameof(Code)); }
        }

        /// <summary>描述</summary>
        [JsonProperty("description")]
        public string Description
        {
            get => _description;
            set { _description = value; OnPropertyChanged(nameof(Description)); }
        }

        /// <summary>排序索引，升序显示</summary>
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
