namespace WeijingControl.Core.Models
{
    /// <summary>
    /// FUXA 组态引擎集成配置模型。
    /// 对应 appsettings.json 中 "Fuxa" 配置节。
    /// 管理 FUXA Server 的 REST API 连接和 MQTT Tag 同步参数。
    /// </summary>
    public class FuxaConfig
    {
        /// <summary>FUXA Server Web 地址（如 http://localhost:1881）。</summary>
        public string ServerUrl { get; set; } = "http://localhost:1881";

        /// <summary>FUXA Server REST API 端口（默认 1881）。</summary>
        public int ApiPort { get; set; } = 1881;

        /// <summary>FUXA 管理员用户名。</summary>
        public string Username { get; set; } = "admin";

        /// <summary>FUXA 管理员密码。</summary>
        public string Password { get; set; } = string.Empty;

        /// <summary>是否使用 MQTT 同步 Tag 数据到 FUXA（true=MQTT, false=仅 REST）。</summary>
        public bool UseMqtt { get; set; } = true;

        /// <summary>MQTT Broker 主机地址（用于 FUXA Tag 同步）。</summary>
        public string MqttBrokerHost { get; set; } = "localhost";

        /// <summary>MQTT Broker 端口。</summary>
        public int MqttBrokerPort { get; set; } = 1883;

        /// <summary>
        /// 构建 FUXA REST API 的完整基础 URL。
        /// </summary>
        /// <returns>以斜杠结尾的 API 基础地址。</returns>
        public string GetApiBaseUrl()
        {
            var url = string.IsNullOrWhiteSpace(ServerUrl) ? $"http://localhost:{ApiPort}" : ServerUrl;
            return url.EndsWith("/") ? url : url + "/";
        }
    }
}
