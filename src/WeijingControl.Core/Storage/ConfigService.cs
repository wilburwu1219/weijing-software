using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Storage
{
    /// <summary>
    /// 配置服务 —— 提供对 appsettings.json 中各配置节的强类型访问。
    /// 通过 IOptionsMonitor 实现配置热重载，无需重启服务即可感知配置变更。
    /// </summary>
    public class ConfigService
    {
        private readonly IOptionsMonitor<MqttConfig> _mqttOptions;
        private readonly IOptionsMonitor<InfluxDbConfig> _influxOptions;
        private readonly IOptionsMonitor<FuxaConfig> _fuxaOptions;
        private readonly IConfiguration _configuration;
        private readonly ILogger<ConfigService> _logger;

        /// <summary>
        /// 构造函数，通过 DI 注入各配置监视器和基础依赖。
        /// </summary>
        /// <param name="mqttOptions">MQTT 配置监视器（支持热重载）。</param>
        /// <param name="influxOptions">InfluxDB 配置监视器（支持热重载）。</param>
        /// <param name="fuxaOptions">FUXA 配置监视器（支持热重载）。</param>
        /// <param name="configuration">原始 IConfiguration 实例（用于读取连接字符串等）。</param>
        /// <param name="logger">日志记录器。</param>
        public ConfigService(
            IOptionsMonitor<MqttConfig> mqttOptions,
            IOptionsMonitor<InfluxDbConfig> influxOptions,
            IOptionsMonitor<FuxaConfig> fuxaOptions,
            IConfiguration configuration,
            ILogger<ConfigService> logger)
        {
            _mqttOptions = mqttOptions;
            _influxOptions = influxOptions;
            _fuxaOptions = fuxaOptions;
            _configuration = configuration;
            _logger = logger;

            _logger.LogInformation("ConfigService 已初始化，配置热重载已启用");
        }

        /// <summary>
        /// 获取当前 MQTT 配置（实时值，随 appsettings.json 热更新）。
        /// </summary>
        /// <returns>当前 MQTT 配置实例。</returns>
        public MqttConfig GetMqttConfig()
        {
            return _mqttOptions.CurrentValue;
        }

        /// <summary>
        /// 获取当前 InfluxDB 配置（实时值，随 appsettings.json 热更新）。
        /// </summary>
        /// <returns>当前 InfluxDB 配置实例。</returns>
        public InfluxDbConfig GetInfluxDbConfig()
        {
            return _influxOptions.CurrentValue;
        }

        /// <summary>
        /// 获取当前 FUXA 配置（实时值，随 appsettings.json 热更新）。
        /// </summary>
        /// <returns>当前 FUXA 配置实例。</returns>
        public FuxaConfig GetFuxaConfig()
        {
            return _fuxaOptions.CurrentValue;
        }

        /// <summary>
        /// 获取 SQLite 数据库连接字符串。
        /// 优先使用 appsettings.json 中 "ConnectionStrings:SQLite" 的配置值；
        /// 若未配置则回退到 ConfigPaths.DatabasePath 构建的默认连接字符串。
        /// </summary>
        /// <returns>SQLite 连接字符串。</returns>
        public string GetConnectionString()
        {
            var configured = _configuration.GetConnectionString("SQLite");
            if (!string.IsNullOrEmpty(configured))
            {
                return configured;
            }

            // 确保数据库目录存在
            ConfigPaths.EnsureDirectories();
            return $"Data Source={ConfigPaths.DatabasePath}";
        }

        /// <summary>
        /// 获取 JWT 配置节。
        /// </summary>
        /// <returns>JWT 配置字典，包含 SecretKey / Issuer / Audience / ExpireHours。</returns>
        public (string SecretKey, string Issuer, string Audience, int ExpireHours) GetJwtConfig()
        {
            var section = _configuration.GetSection("Jwt");
            return (
                SecretKey: section["SecretKey"] ?? string.Empty,
                Issuer: section["Issuer"] ?? "WeijingControl",
                Audience: section["Audience"] ?? "WeijingControlClients",
                ExpireHours: int.TryParse(section["ExpireHours"], out var h) ? h : 24
            );
        }
    }
}
