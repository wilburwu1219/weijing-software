namespace WeijingControl.Core.Models
{
    /// <summary>
    /// MQTT 桥接配置模型。
    /// 对应 appsettings.json 中 "Mqtt" 配置节。
    /// 支持 KNX ↔ MQTT 双向桥接的连接参数、QoS、TLS 及自动重连策略。
    /// </summary>
    public class MqttConfig
    {
        /// <summary>MQTT Broker 主机地址（IP 或域名）。</summary>
        public string BrokerHost { get; set; } = "localhost";

        /// <summary>MQTT Broker 端口号（默认 1883，TLS 时为 8883）。</summary>
        public int BrokerPort { get; set; } = 1883;

        /// <summary>MQTT 客户端唯一标识。多实例部署时需保证唯一。</summary>
        public string ClientId { get; set; } = "weijing-control";

        /// <summary>MQTT 用户名（空表示匿名连接）。</summary>
        public string Username { get; set; } = string.Empty;

        /// <summary>MQTT 密码。</summary>
        public string Password { get; set; } = string.Empty;

        /// <summary>QoS 服务质量等级（0=至多一次, 1=至少一次, 2=恰好一次）。</summary>
        public int QosLevel { get; set; } = 1;

        /// <summary>是否启用 TLS 加密传输。</summary>
        public bool TlsEnabled { get; set; } = false;

        /// <summary>TLS 加密端口（默认 8883）。</summary>
        public int TlsPort { get; set; } = 8883;

        /// <summary>是否启用自动重连。</summary>
        public bool AutoReconnect { get; set; } = true;

        /// <summary>重连间隔（秒），指数退避起始值。</summary>
        public int ReconnectInterval { get; set; } = 5;

        /// <summary>
        /// 租户前缀，用于 MQTT 主题命名（如 weijing/floor-3/light/status）。
        /// 多租户部署时替换为租户标识。
        /// </summary>
        public string TenantPrefix { get; set; } = "weijing";

        /// <summary>
        /// 构建 MQTT 主题根前缀，如 "weijing/"。
        /// </summary>
        /// <returns>以斜杠结尾的租户前缀。</returns>
        public string GetTopicRoot()
        {
            var prefix = string.IsNullOrWhiteSpace(TenantPrefix) ? "weijing" : TenantPrefix;
            return prefix.EndsWith("/") ? prefix : prefix + "/";
        }
    }
}
