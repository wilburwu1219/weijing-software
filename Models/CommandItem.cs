using System;
using System.ComponentModel;

namespace KnxDebugger.Models
{
    /// <summary>
    /// 组地址指令条目模型
    /// </summary>
    public class CommandItem : INotifyPropertyChanged
    {
        private bool _enabled = true;
        private string _groupAddress = "1/1/1";
        private string _dptType = "DPT 1.001 (Switch)";
        private string _value = "1";
        private string _messageType = "Write";
        private string _priority = "Low";
        private int _interval = 1000;

        public int Index { get; set; }

        public bool Enabled
        {
            get => _enabled;
            set { _enabled = value; OnPropertyChanged(nameof(Enabled)); }
        }

        public string GroupAddress
        {
            get => _groupAddress;
            set { _groupAddress = value; OnPropertyChanged(nameof(GroupAddress)); }
        }

        public string DptType
        {
            get => _dptType;
            set { _dptType = value; OnPropertyChanged(nameof(DptType)); }
        }

        public string Value
        {
            get => _value;
            set { _value = value; OnPropertyChanged(nameof(Value)); }
        }

        public string MessageType
        {
            get => _messageType;
            set { _messageType = value; OnPropertyChanged(nameof(MessageType)); }
        }

        public string Priority
        {
            get => _priority;
            set { _priority = value; OnPropertyChanged(nameof(Priority)); }
        }

        public int Interval
        {
            get => _interval;
            set { _interval = value; OnPropertyChanged(nameof(Interval)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
