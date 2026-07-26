using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using System.Text;
using WeijingControl.Api.Hubs;
using WeijingControl.Api.Middleware;
using WeijingControl.Core.Extensions;
using WeijingControl.Core.Storage.SQLite;

// ── Serilog bootstrap ──────────────────────────────────────────────
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(BuildConfiguration())
    .CreateLogger();

try
{
    Log.Information("蔚境智控 API 服务启动中...");
    await RunApplication(args);
}
catch (Exception ex)
{
    Log.Fatal(ex, "服务因未处理异常而终止");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

/// <summary>
/// 构建初始 IConfiguration（在 WebApplication 创建之前用于 Serilog 配置读取）。
/// </summary>
static IConfiguration BuildConfiguration()
{
    return new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
        .AddJsonFile($"appsettings.{Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production"}.json",
                     optional: true, reloadOnChange: true)
        .AddEnvironmentVariables()
        .Build();
}

/// <summary>
/// 主应用构建与运行逻辑。
/// </summary>
static async Task RunApplication(string[] args)
{
    var builder = WebApplication.CreateBuilder(args);

    // ── Serilog 集成 ────────────────────────────────────────────────
    builder.Host.UseSerilog((context, services, configuration) =>
    {
        configuration.ReadFrom.Configuration(context.Configuration);
    });

    // ── 注册 Core 服务 ──────────────────────────────────────────────
    builder.Services.AddWeijingCore(builder.Configuration);

    // ── MVC 控制器 ──────────────────────────────────────────────────
    builder.Services.AddControllers()
        .AddNewtonsoftJson();

    // ── SignalR 实时推送 ───────────────────────────────────────────
    builder.Services.AddSignalR()
        .AddNewtonsoftJsonProtocol();

    // ── JWT 认证 ───────────────────────────────────────────────────
    var jwtSection = builder.Configuration.GetSection("Jwt");
    var jwtKey = jwtSection["SecretKey"]
        ?? (builder.Environment.IsDevelopment()
            ? "DevelopmentOnly_TestSecretKey_AtLeast32Characters!!"
            : throw new InvalidOperationException("JWT SecretKey 未配置"));

    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = jwtSection["Issuer"] ?? "WeijingControl",
                ValidAudience = jwtSection["Audience"] ?? "WeijingControlClients",
                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(jwtKey)),
                ClockSkew = TimeSpan.FromMinutes(1)
            };
        });

    builder.Services.AddAuthorization();

    // ── CORS ───────────────────────────────────────────────────────
    var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins")
        .Get<string[]>() ?? new[] { "*" };

    builder.Services.AddCors(options =>
    {
        options.AddDefaultPolicy(policy =>
        {
            if (corsOrigins.Contains("*"))
            {
                policy.AllowAnyOrigin()
                      .AllowAnyMethod()
                      .AllowAnyHeader();
            }
            else
            {
                policy.WithOrigins(corsOrigins)
                      .AllowAnyMethod()
                      .AllowAnyHeader()
                      .AllowCredentials();
            }
        });
    });

    // ── Swagger（开发环境）─────────────────────────────────────────
    if (builder.Environment.IsDevelopment())
    {
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
    }

    var app = builder.Build();

    // ── 中间件管道 ──────────────────────────────────────────────────
    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseSerilogRequestLogging();
    app.UseMiddleware<ExceptionHandlingMiddleware>();
    app.UseCors();
    app.UseMiddleware<JwtAuthMiddleware>();
    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();

    // ── 数据库种子初始化（首次空库时种入默认管理员 admin/admin123）──
    await WeijingControl.Core.Storage.SQLite.DbSeeder.SeedAsync(app.Services);

    // ── SignalR Hub 路由映射 ──────────────────────────────────────
    app.MapHub<StatusHub>("/hubs/status");
    app.MapHub<GatewayHub>("/hubs/gateway");

    app.Run();
}

/// <summary>
/// 暴露 Program 类为 partial，使 WebApplicationFactory&lt;Program&gt; 可在集成测试中引用。
/// </summary>
public partial class Program { }
