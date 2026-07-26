using System;

namespace WeijingControl.Core.Storage.SQLite.Entities
{
    /// <summary>
    /// 网关实体 — 对应 gateways 表。
    /// </summary>
    public class GatewayEntity
    {
        /// <summary>唯一标识（GUID）</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>网关名称</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>IP 地址</summary>
        public string IpAddress { get; set; } = string.Empty;

        /// <summary>端口号（默认 3671）</summary>
        public int Port { get; set; } = 3671;

        /// <summary>连接模式："Routing" 或 "Tunneling"</summary>
        public string ConnectionMode { get; set; } = "Tunneling";

        /// <summary>本地绑定 IP（可空）</summary>
        public string LocalIp { get; set; } = string.Empty;

        /// <summary>是否启用</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>心跳检测间隔（秒）</summary>
        public int HeartbeatIntervalSec { get; set; } = 30;

        /// <summary>断线重连间隔（秒）</summary>
        public int ReconnectIntervalSec { get; set; } = 10;

        /// <summary>负载均衡策略："RoundRobin", "LeastLoad", "Nearest"</summary>
        public string LoadBalanceStrategy { get; set; } = "RoundRobin";

        /// <summary>排序序号</summary>
        public int SortOrder { get; set; } = 0;

        /// <summary>创建时间（UTC ISO 8601 字符串）</summary>
        public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("o");
    }
}
