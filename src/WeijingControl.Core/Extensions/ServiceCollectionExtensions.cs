using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WeijingControl.Core.Dpt;
using WeijingControl.Core.Energy;
using WeijingControl.Core.Ets;
using WeijingControl.Core.Fuxa;
using WeijingControl.Core.InfluxDb;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models;
using WeijingControl.Core.Mqtt;
using WeijingControl.Core.Scheduling;
using WeijingControl.Core.Services;
using WeijingControl.Core.Storage;
using WeijingControl.Core.Storage.SQLite;
using WeijingControl.Core.Storage.SQLite.Repositories;

namespace WeijingControl.Core.Extensions
{
    /// <summary>
    /// DI 容器注册扩展方法 —— 统一注册蔚境智控核心层所有服务。
    /// 在 API 项目和 WPF 项目的启动入口中调用 services.AddWeijingCore(configuration) 即可。
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// 注册蔚境智控核心服务到 DI 容器。
        /// 包括：配置绑定、ConfigService、EF Core DbContext、HttpClient 工厂。
        /// 后续 Batch 将逐步补充 KNX 通信、DPT 编解码、MQTT 桥接、InfluxDB 写入等服务的注册。
        /// </summary>
        /// <param name="services">服务集合。</param>
        /// <param name="configuration">应用配置（appsettings.json）。</param>
        /// <returns>服务集合（支持链式调用）。</returns>
        public static IServiceCollection AddWeijingCore(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            // ── 确保基础目录存在 ──────────────────────────────────────
            ConfigPaths.EnsureDirectories();

            // ── 注册配置选项（绑定 appsettings.json 配置节，支持热重载）──
            services.Configure<MqttConfig>(configuration.GetSection("Mqtt"));
            services.Configure<InfluxDbConfig>(configuration.GetSection("InfluxDb"));
            services.Configure<FuxaConfig>(configuration.GetSection("Fuxa"));

            // ── 注册 ConfigService（单例，提供强类型配置访问）──────────
            services.AddSingleton<ConfigService>();

            // ── 注册 EF Core DbContext ─────────────────────────────────
            var connectionString = configuration.GetConnectionString("SQLite")
                ?? $"Data Source={ConfigPaths.DatabasePath}";

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(connectionString), ServiceLifetime.Scoped);

            // ── 注册仓储层（Scoped 生命周期）─────────────────────────
            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IGatewayRepository, GatewayRepository>();
            services.AddScoped<IDevicePointRepository, DevicePointRepository>();
            services.AddScoped<IScheduleTaskRepository, ScheduleTaskRepository>();
            services.AddScoped<ISceneRepository, SceneRepository>();
            services.AddScoped<IEnergyMeterRepository, EnergyMeterRepository>();
            services.AddScoped<IHolidayRepository, HolidayRepository>();
            services.AddScoped<IAuditLogRepository, AuditLogRepository>();

            // ── 注册 InfluxDB 写入服务（Singleton，内部 Channel 批量写入）──
            services.AddSingleton<IInfluxDbWriter, InfluxDbWriter>();
            services.AddSingleton<InfluxDbQueryService>();

            // ── 注册 HttpClient 工厂 ───────────────────────────────────
            services.AddHttpClient();

            // ── 注册 Serilog 日志（Core 层使用）────────────────────────
            // Serilog.AspNetCore 已通过 NuGet 引入，由宿主 UseSerilog 激活。

            // ── 注册 DPT 编解码（T06）────────────────────────────────
            // DptRegistry 注册表（单例，内部注册 15 种 DPT handler）
            services.AddSingleton<DptRegistry>();
            // DPT 处理器（策略调度器，单例）
            services.AddSingleton<IDptProcessor, DptProcessor>();

            // ── 注册 KNX 多网关管理（T07）───────────────────────────
            // 网关事件总线（单例，解耦事件源与消费者）
            services.AddSingleton<GatewayEventBus>();
            // 网关健康监控器（单例，定时检测 + 指数退避重连）
            services.AddSingleton<GatewayHealthMonitor>();
            // 多网关管理器（单例，统一管理 ≤254 个网关）
            services.AddSingleton<IGatewayManager, GatewayManager>();

            // ── 注册轮询引擎（T08）──────────────────────────────────
            // 轮询引擎（单例，全量轮询 + 增量同步）
            services.AddSingleton<IPollingEngine, PollingEngine>();

            // ── 注册 ETS 解析（T09-T10）──────────────────────────────
            // .knxproj 明文解析器（单例）
            services.AddSingleton<KnxprojParser>();
            // knxkeys 解密器（单例，当前为兜底策略）
            services.AddSingleton<KnxkeysDecryptor>();
            // knxkeys 加密文件解析器（单例）
            services.AddSingleton<KnxkeysParser>();

            // ── 注册报文日志（T11）──────────────────────────────────
            // TelegramLogger 订阅事件总线写入 InfluxDB（单例）
            services.AddSingleton<TelegramLogger>();

            // ── 注册 MQTT 桥接（T12）───────────────────────────────
            // 注册 MqttConfig 工厂（从 ConfigService 获取当前配置快照）
            services.AddSingleton<MqttConfig>(sp => sp.GetRequiredService<ConfigService>().GetMqttConfig());
            // MQTT 客户端封装（单例，管理连接和重连）
            services.AddSingleton<MqttClientWrapper>();
            // MQTT 主题构建器（单例）
            services.AddSingleton<MqttTopicBuilder>();
            // MQTT 消息序列化器（单例）
            services.AddSingleton<MqttMessageSerializer>();
            // MQTT 订阅管理器（单例）
            services.AddSingleton<MqttSubscriptionManager>();
            // MQTT 双向桥接（单例）
            services.AddSingleton<IMqttBridge, MqttBridge>();

            // ── 注册能耗采集（T13）──────────────────────────────────
            // 能耗采集器（单例，KNX 总线采集 + 定时全量采集）
            services.AddSingleton<IEnergyCollector, EnergyCollector>();
            // 能耗统计服务（单例，Flux 聚合查询）
            services.AddSingleton<EnergyStatisticsService>();
            // 能耗报表生成器（单例，CSV 报表）
            services.AddSingleton<EnergyReportGenerator>();

            // ═══════════════════════════════════════════════════════════════
            // 以下服务将在后续 Batch 中逐步注册：
            //
            // ✓ T04 (SQLite + 仓储层) — 已完成
            // ✓ T05 (InfluxDB 写入) — 已完成
            // ✓ T06 (DPT 编解码) — 已完成
            // ✓ T07 (多网关管理) — 已完成
            // ✓ T08 (轮询引擎) — 已完成
            // ✓ T09 (ETS knxproj 解析) — 已完成
            // ✓ T10 (knxkeys 解密) — 已完成
            // ✓ T11 (报文日志) — 已完成
            // ✓ T12 (MQTT 桥接) — 已完成
            // ✓ T13 (能耗采集) — 已完成
            // ✓ T14 (任务调度) — 已完成
            // ✓ T15 (场景引擎) — 已完成
            // ✓ T16 (认证授权) — 已完成
            // ✓ T17 (FUXA 集成) — 已完成
            // ═══════════════════════════════════════════════════════════════

            // ── 注册 FUXA 集成（T17）──────────────────────────────────
            // FUXA 连接器（单例，通过 HttpClientFactory 与 FUXA Server 交互）
            services.AddSingleton<IFuxaConnector, FuxaConnector>();
            // FUXA Tag 自动同步服务（单例，订阅 EventBus 实时同步状态值到 FUXA）
            services.AddSingleton<FuxaTagSyncService>();
            // FUXA MQTT 集成适配器（单例，UseMqtt=true 时通过 MQTT 桥接双向同步）
            services.AddSingleton<FuxaMqttIntegration>();

            // ── 注册任务调度（T14）────────────────────────────────────
            // 节假日日历提供者（单例，缓存节假日数据）
            services.AddSingleton<HolidayCalendarProvider>();
            // Quartz 任务触发器构建器（单例）
            services.AddSingleton<TaskTriggerBuilder>();
            // Quartz 任务调度器（单例，管理 20000+ 定时任务）
            services.AddSingleton<ITaskScheduler, QuartzTaskScheduler>();

            // ── 注册场景引擎（T15）──────────────────────────────────
            // 场景引擎（单例，订阅 EventBus 硬件联动 + 软件联动）
            services.AddSingleton<ISceneEngine, SceneEngine>();

            // ── 注册认证授权（T16）──────────────────────────────────
            // JWT 令牌服务（单例，无状态令牌生成/验证）
            services.AddSingleton<JwtTokenService>();
            // 审计日志服务（Scoped，每请求一个实例）
            services.AddScoped<AuditService>();
            // 认证授权服务（Scoped，BCrypt + JWT + 3次失败锁30秒）
            services.AddScoped<AuthService>();

            return services;
        }
    }
}
