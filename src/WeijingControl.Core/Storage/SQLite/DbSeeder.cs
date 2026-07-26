using System;
using System.Threading.Tasks;
using BCrypt.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite
{
    /// <summary>
    /// 数据库种子初始化工具。
    /// 在 API 启动时对空库幂等种入默认管理员角色与 admin/admin123 用户，
    /// 确保首次运行（或测试临时库）可通过 /auth/login 正常登录。
    /// 整段逻辑容错，失败仅记录警告并继续启动，不阻断应用（参考 ConfigPaths.EnsureDirectories 风格）。
    /// </summary>
    public static class DbSeeder
    {
        /// <summary>
        /// 对 SQLite 数据库执行幂等种子初始化。
        /// 1) 确保表结构存在；2) 不存在则种入 admin 角色；3) 不存在则种入 admin 用户。
        /// 可安全重复调用：已存在 admin 角色/用户则跳过。
        /// </summary>
        /// <param name="provider">根 IServiceProvider（如 app.Services）。内部自行创建 Scope。</param>
        public static async Task SeedAsync(IServiceProvider provider)
        {
            try
            {
                // 自行创建 Scope，避免调用方重复包 scope。
                using var scope = provider.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                // 确保表结构存在（对测试用的临时库同样安全）。
                await context.Database.EnsureCreatedAsync();

                // 幂等种入默认管理员角色。
                if (!await context.Roles.AnyAsync(r => r.Id == "admin"))
                {
                    context.Roles.Add(new RoleEntity
                    {
                        Id = "admin",
                        Name = "管理员",
                        Level = 0,
                        Description = "系统管理员"
                    });
                    await context.SaveChangesAsync();
                }

                // 幂等种入默认管理员用户（BCrypt 工作因子 12，与 AuthService 一致）。
                if (!await context.Users.AnyAsync(u => u.Username == "admin"))
                {
                    context.Users.Add(new UserEntity
                    {
                        Username = "admin",
                        PasswordHash = BCrypt.Net.BCrypt.HashPassword("admin123", 12),
                        RoleId = "admin",
                        AreaRestriction = "全部区域",
                        Phone = string.Empty
                    });
                    await context.SaveChangesAsync();
                }
            }
            catch (Exception ex)
            {
                // 容错：种子失败不应阻断启动。
                // 注：DbSeeder 为静态类，C# 不允许静态类作为泛型类型参数（CS0718），
                // 故使用 ILoggerFactory 以 "DbSeeder" 类别记录，等价于 ILogger<DbSeeder>。
                var loggerFactory = provider.GetService<ILoggerFactory>();
                var logger = loggerFactory?.CreateLogger("WeijingControl.Core.Storage.SQLite.DbSeeder");
                logger?.LogWarning(ex, "数据库种子初始化失败（已忽略，应用继续启动）");
            }
        }
    }
}
