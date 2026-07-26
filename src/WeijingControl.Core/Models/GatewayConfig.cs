using System;
using System.ComponentModel;
using WeijingControl.Core.Models.Enums;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// 网关配置模型 — 表示一个 KNX IP 网关的连接配置。
    /// 支持多网关管理、Routing/Tunneling 模式和负载均衡策略。
    /// </summary>
    public class GatewayConfig : INotifyPropertyChanged
    {
        private string _id = Guid.NewGuid().ToString();
        private string _name = string.Empty;
        private string _ipAddress = string.Empty;
        private int _port = 3671;
        private GatewayConnectionMode _connectionMode = GatewayConnectionMode.Tunneling;
        private string _localIp = string.Empty;
        private bool _enabled = true;
        private int _heartbeatIntervalSec = 30;
        private int _reconnectIntervalSec = 10;
        private LoadBalanceStrategy _loadBalanceStrategy = LoadBalanceStrategy.RoundRobin;
        private int _sortOrder = 0;
        private DateTime _createdAt = DateTime.UtcNow;

        /// <summary>唯一标识（GUID）</summary>
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        /// <summary>网关名称（显示用）</summary>
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        /// <summary>网关 IP 地址</summary>
        public string IpAddress
        {
            get => _ipAddress;
            set { _ipAddress = value; OnPropertyChanged(nameof(IpAddress)); }
        }

        /// <summary>端口号（KNXnet/IP 默认 3671）</summary>
        public int Port
        {
            get => _port;
            set { _port = value; OnPropertyChanged(nameof(Port)); }
        }

        /// <summary>连接模式：Routing（组播）或 Tunneling（隧道）</summary>
        public GatewayConnectionMode ConnectionMode
        {
            get => _connectionMode;
            set { _connectionMode = value; OnPropertyChanged(nameof(ConnectionMode)); }
        }

        /// <summary>本地绑定 IP（Tunneling 模式可选指定）</summary>
        public string LocalIp
        {
            get => _localIp;
            set { _localIp = value; OnPropertyChanged(nameof(LocalIp)); }
        }

        /// <summary>是否启用</summary>
        public bool Enabled
        {
            get => _enabled;
            set { _enabled = value; OnPropertyChanged(nameof(Enabled)); }
        }

        /// <summary>心跳检测间隔（秒，默认 30）</summary>
        public int HeartbeatIntervalSec
        {
            get => _heartbeatIntervalSec;
            set { _heartbeatIntervalSec = value; OnPropertyChanged(nameof(HeartbeatIntervalSec)); }
        }

        /// <summary>断线重连间隔（秒，默认 10）</summary>
        public int ReconnectIntervalSec
        {
            get => _reconnectIntervalSec;
            set { _reconnectIntervalSec = value; OnPropertyChanged(nameof(ReconnectIntervalSec)); }
        }

        /// <summary>负载均衡策略</summary>
        public LoadBalanceStrategy LoadBalanceStrategy
        {
            get => _loadBalanceStrategy;
            set { _loadBalanceStrategy = value; OnPropertyChanged(nameof(LoadBalanceStrategy)); }
        }

        /// <summary>排序序号（多网关列表显示顺序）</summary>
        public int SortOrder
        {
            get => _sortOrder;
            set { _sortOrder = value; OnPropertyChanged(nameof(SortOrder)); }
        }

        /// <summary>创建时间（UTC）</summary>
        public DateTime CreatedAt
        {
            get => _createdAt;
            set { _createdAt = value; OnPropertyChanged(nameof(CreatedAt)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
