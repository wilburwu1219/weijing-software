using System;
using System.ComponentModel;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// 节假日模型 — 用于定时任务的节假日排除/特殊处理。
    /// </summary>
    public class Holiday : INotifyPropertyChanged
    {
        private string _id = Guid.NewGuid().ToString();
        private DateTime _date = DateTime.Today;
        private string _name = string.Empty;
        private string _holidayType = "public";
        private string _region = string.Empty;

        /// <summary>唯一标识（GUID）</summary>
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        /// <summary>日期</summary>
        public DateTime Date
        {
            get => _date;
            set { _date = value; OnPropertyChanged(nameof(Date)); }
        }

        /// <summary>节假日名称</summary>
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        /// <summary>节假日类型："public"（法定）、"lunar"（农历）、"custom"（自定义）</summary>
        public string HolidayType
        {
            get => _holidayType;
            set { _holidayType = value; OnPropertyChanged(nameof(HolidayType)); }
        }

        /// <summary>适用区域（空表示全局）</summary>
        public string Region
        {
            get => _region;
            set { _region = value; OnPropertyChanged(nameof(Region)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
