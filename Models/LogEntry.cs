using System;
using System.ComponentModel;

namespace KnxDebugger.Models
{
    /// <summary>
    /// 日志类别
    /// </summary>
    public enum LogCategory
    {
        /// <summary>系统日志（用户操作、应用事件）</summary>
        System,
        /// <summary>总线日志（KNX 通信）</summary>
        Bus
    }

    /// <summary>
    /// 日志级别
    /// </summary>
    public enum LogLevel
    {
        /// <summary>信息</summary>
        Info,
        /// <summary>警告</summary>
        Warning,
        /// <summary>错误</summary>
        Error
    }

    /// <summary>
    /// 日志条目模型 — 统一管理系统日志和总线日志。
    /// 实现 INotifyPropertyChanged 以支持 UI 绑定和着色。
    /// </summary>
    public class LogEntry : INotifyPropertyChanged
    {
        private string _timestamp = DateTime.Now.ToString("HH:mm:ss");
        private LogCategory _category = LogCategory.System;
        private LogLevel _level = LogLevel.Info;
        private string _message = string.Empty;

        /// <summary>时间戳 "HH:mm:ss"</summary>
        public string Timestamp
        {
            get => _timestamp;
            set { _timestamp = value; OnPropertyChanged(nameof(Timestamp)); }
        }

        /// <summary>日志类别</summary>
        public LogCategory Category
        {
            get => _category;
            set { _category = value; OnPropertyChanged(nameof(Category)); }
        }

        /// <summary>日志级别</summary>
        public LogLevel Level
        {
            get => _level;
            set { _level = value; OnPropertyChanged(nameof(Level)); }
        }

        /// <summary>日志消息</summary>
        public string Message
        {
            get => _message;
            set { _message = value; OnPropertyChanged(nameof(Message)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
