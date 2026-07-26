using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Models;
using WeijingControl.Core.Storage.SQLite;
using WeijingControl.Core.Storage.SQLite.Entities;
using WeijingControl.Core.Storage.SQLite.Repositories;

namespace WeijingControl.Core.Services
{
    /// <summary>
    /// 登录认证结果。
    /// </summary>
    public class AuthResult
    {
        /// <summary>是否认证成功</summary>
        public bool Success { get; set; }

        /// <summary>JWT 令牌（成功时）</summary>
        public string? Token { get; set; }

        /// <summary>用户信息（成功时）</summary>
        public UserInfo? User { get; set; }

        /// <summary>用户角色（成功时）</summary>
        public Role? Role { get; set; }

        /// <summary>错误信息（失败时）</summary>
        public string? ErrorMessage { get; set; }

        /// <summary>剩余锁定秒数（账户被锁定时）</summary>
        public int LockRemainingSeconds { get; set; }
    }

    /// <summary>
    /// 登录失败追踪记录（进程级共享状态）。
    /// </summary>
    internal class LoginFailureTracker
    {
        /// <summary>失败次数</summary>
        public int FailureCount { get; set; }

        /// <summary>首次失败时间（UTC）</summary>
        public DateTime FirstFailureAt { get; set; }

        /// <summary>锁定到期时间（UTC，可空表示未锁定）</summary>
        public DateTime? LockUntil { get; set; }
    }

    /// <summary>
    /// 认证授权服务 — Core 版实现。
    /// 
    /// 功能：
    /// 1. 用户登录认证 — BCrypt 密码哈希验证 + JWT 令牌生成；
    /// 2. 密码修改 — 验证旧密码后更新 BCrypt 哈希；
    /// 3. 登录失败保护 — 连续 3 次失败锁定 30 秒；
    /// 4. 审计日志 — 所有登录/登出操作记录到 audit_logs 表。
    /// 
    /// 密码哈希使用 BCrypt.Net.BCrypt，工作因子（WorkFactor）= 12。
    /// JWT 令牌通过 JwtTokenService 生成，包含用户 ID、用户名、角色、权限级别等 Claims。
    /// </summary>
    public class AuthService
    {
        /// <summary>BCrypt 工作因子（计算成本，12 = 约 250ms/次）</summary>
        private const int BcryptWorkFactor = 12;

        /// <summary>最大登录失败次数（超过后锁定）</summary>
        private const int MaxLoginFailures = 3;

        /// <summary>锁定时长（秒）</summary>
        private const int LockDurationSeconds = 30;

        /// <summary>失败追踪窗口（秒）— 超过此时间的失败记录自动重置</summary>
        private const int FailureWindowSeconds = 300; // 5 分钟

        private readonly IUserRepository _userRepository;
        private readonly IServiceProvider _serviceProvider;
        private readonly JwtTokenService _jwtTokenService;
        private readonly AuditService _auditService;
        private readonly ILogger<AuthService>? _logger;

        /// <summary>
        /// 登录失败追踪表 — 用户名 → 失败记录。
        /// 静态字段，跨请求共享（因为 AuthService 是 Scoped 生命周期）。
        /// </summary>
        private static readonly ConcurrentDictionary<string, LoginFailureTracker> _failureTrackers = new();

        /// <summary>
        /// 构造认证授权服务。
        /// </summary>
        /// <param name="userRepository">用户仓储。</param>
        /// <param name="serviceProvider">服务提供者（用于解析 AppDbContext 查询角色）。</param>
        /// <param name="jwtTokenService">JWT 令牌服务。</param>
        /// <param name="auditService">审计日志服务。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public AuthService(
            IUserRepository userRepository,
            IServiceProvider serviceProvider,
            JwtTokenService jwtTokenService,
            AuditService auditService,
            ILogger<AuthService>? logger = null)
        {
            _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _jwtTokenService = jwtTokenService ?? throw new ArgumentNullException(nameof(jwtTokenService));
            _auditService = auditService ?? throw new ArgumentNullException(nameof(auditService));
            _logger = logger;
        }

        /// <summary>
        /// 用户登录认证。
        /// 
        /// 流程：
        /// 1. 检查账户是否被锁定（连续 3 次失败 → 锁定 30 秒）；
        /// 2. 通过用户名查找用户；
        /// 3. BCrypt 验证密码哈希；
        /// 4. 成功 → 重置失败计数、更新 LastLoginAt、生成 JWT、记录审计日志；
        /// 5. 失败 → 递增失败计数、达到阈值则锁定、记录审计日志。
        /// </summary>
        /// <param name="username">用户名。</param>
        /// <param name="password">明文密码。</param>
        /// <param name="ipAddress">客户端 IP 地址（用于审计日志）。</param>
        /// <returns>认证结果。</returns>
        public async Task<AuthResult> LoginAsync(string username, string password, string ipAddress = "")
        {
            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                return new AuthResult
                {
                    Success = false,
                    ErrorMessage = "用户名和密码不能为空"
                };
            }

            // 1. 检查账户锁定状态
            var lockRemaining = CheckLockStatus(username);
            if (lockRemaining > 0)
            {
                _logger?.LogWarning("账户已锁定: User={User}, Remaining={Seconds}s", username, lockRemaining);

                return new AuthResult
                {
                    Success = false,
                    ErrorMessage = $"账户已被锁定，请 {lockRemaining} 秒后重试",
                    LockRemainingSeconds = lockRemaining
                };
            }

            // 2. 查找用户
            var userEntity = await _userRepository.GetByUsernameAsync(username);

            if (userEntity == null)
            {
                // 用户不存在 — 记录失败（不暴露用户是否存在）
                RecordLoginFailure(username);
                await _auditService.LogLoginAsync(string.Empty, username, false, ipAddress, "用户不存在");

                _logger?.LogWarning("登录失败 — 用户不存在: User={User}", username);

                return new AuthResult
                {
                    Success = false,
                    ErrorMessage = "用户名或密码错误"
                };
            }

            // 3. BCrypt 密码验证
            bool passwordValid = false;

            if (!string.IsNullOrEmpty(userEntity.PasswordHash))
            {
                try
                {
                    passwordValid = BCrypt.Net.BCrypt.Verify(password, userEntity.PasswordHash);
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "BCrypt 验证异常: User={User}", username);
                    passwordValid = false;
                }
            }

            // 4a. 密码验证成功
            if (passwordValid)
            {
                // 重置失败计数
                ResetLoginFailures(username);

                // 更新最后登录时间
                userEntity.LastLoginAt = DateTime.UtcNow.ToString("o");
                await _userRepository.UpdateAsync(userEntity);
                await _userRepository.SaveChangesAsync();

                // 查找角色
                var role = await GetRoleAsync(userEntity.RoleId);

                // 转换为 UserInfo 模型
                var userInfo = ConvertEntityToUserInfo(userEntity);

                // 生成 JWT 令牌
                var token = _jwtTokenService.GenerateToken(userInfo, role);

                // 记录审计日志
                await _auditService.LogLoginAsync(userEntity.Id, username, true, ipAddress);

                _logger?.LogInformation("用户登录成功: User={User}, Role={Role}",
                    username, role?.Name ?? "Unknown");

                return new AuthResult
                {
                    Success = true,
                    Token = token,
                    User = userInfo,
                    Role = role
                };
            }

            // 4b. 密码验证失败
            var failureCount = RecordLoginFailure(username);
            var isLocked = failureCount >= MaxLoginFailures;

            await _auditService.LogLoginAsync(
                userEntity.Id,
                username,
                false,
                ipAddress,
                isLocked ? $"密码错误，连续失败 {failureCount} 次，账户已锁定" : "密码错误");

            _logger?.LogWarning("登录失败 — 密码错误: User={User}, Failures={Count}, Locked={Locked}",
                username, failureCount, isLocked);

            if (isLocked)
            {
                return new AuthResult
                {
                    Success = false,
                    ErrorMessage = $"连续登录失败 {MaxLoginFailures} 次，账户已锁定 {LockDurationSeconds} 秒",
                    LockRemainingSeconds = LockDurationSeconds
                };
            }

            return new AuthResult
            {
                Success = false,
                ErrorMessage = "用户名或密码错误"
            };
        }

        /// <summary>
        /// 用户登出 — 记录审计日志。
        /// </summary>
        /// <param name="userId">用户 ID。</param>
        /// <param name="username">用户名。</param>
        /// <param name="ipAddress">客户端 IP 地址。</param>
        /// <returns>登出任务。</returns>
        public Task LogoutAsync(string userId, string username, string ipAddress = "")
        {
            return _auditService.LogLogoutAsync(userId, username, ipAddress);
        }

        /// <summary>
        /// 修改密码 — 验证旧密码后更新 BCrypt 哈希。
        /// </summary>
        /// <param name="userId">用户 ID。</param>
        /// <param name="oldPassword">旧密码。</param>
        /// <param name="newPassword">新密码。</param>
        /// <returns>是否修改成功。</returns>
        public async Task<bool> ChangePasswordAsync(string userId, string oldPassword, string newPassword)
        {
            if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(oldPassword) || string.IsNullOrEmpty(newPassword))
            {
                return false;
            }

            // 密码强度校验
            if (newPassword.Length < 6)
            {
                _logger?.LogWarning("修改密码失败 — 新密码长度不足: User={User}", userId);
                return false;
            }

            var userEntity = await _userRepository.GetByIdAsync(userId);
            if (userEntity == null)
            {
                _logger?.LogWarning("修改密码失败 — 用户不存在: UserId={UserId}", userId);
                return false;
            }

            // 验证旧密码
            bool oldPasswordValid = false;
            if (!string.IsNullOrEmpty(userEntity.PasswordHash))
            {
                try
                {
                    oldPasswordValid = BCrypt.Net.BCrypt.Verify(oldPassword, userEntity.PasswordHash);
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "修改密码 — BCrypt 验证旧密码异常: UserId={UserId}", userId);
                }
            }

            if (!oldPasswordValid)
            {
                _logger?.LogWarning("修改密码失败 — 旧密码验证失败: UserId={UserId}", userId);
                return false;
            }

            // 生成新密码哈希
            userEntity.PasswordHash = HashPassword(newPassword);

            await _userRepository.UpdateAsync(userEntity);
            await _userRepository.SaveChangesAsync();

            // 记录审计日志
            await _auditService.LogAsync(userId, "password_change", userId, "用户修改密码");

            _logger?.LogInformation("密码修改成功: UserId={UserId}", userId);

            return true;
        }

        /// <summary>
        /// 获取用户及其角色信息。
        /// </summary>
        /// <param name="userId">用户 ID。</param>
        /// <returns>用户信息和角色元组；用户不存在返回 null。</returns>
        public async Task<(UserInfo User, Role Role)?> GetUserWithRoleAsync(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return null;

            var userEntity = await _userRepository.GetByIdAsync(userId);
            if (userEntity == null) return null;

            var role = await GetRoleAsync(userEntity.RoleId);
            var userInfo = ConvertEntityToUserInfo(userEntity);

            return (userInfo, role);
        }

        /// <summary>
        /// 验证用户凭据（不生成令牌，不记录审计日志）。
        /// 用于内部服务调用或二次验证。
        /// </summary>
        /// <param name="username">用户名。</param>
        /// <param name="password">明文密码。</param>
        /// <returns>验证是否通过。</returns>
        public async Task<bool> ValidateUserAsync(string username, string password)
        {
            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                return false;
            }

            var userEntity = await _userRepository.GetByUsernameAsync(username);
            if (userEntity == null || string.IsNullOrEmpty(userEntity.PasswordHash))
            {
                return false;
            }

            try
            {
                return BCrypt.Net.BCrypt.Verify(password, userEntity.PasswordHash);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "ValidateUserAsync — BCrypt 验证异常: User={User}", username);
                return false;
            }
        }

        /// <summary>
        /// 对明文密码进行 BCrypt 哈希（工具方法）。
        /// </summary>
        /// <param name="password">明文密码。</param>
        /// <returns>BCrypt 哈希字符串。</returns>
        public static string HashPassword(string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                throw new ArgumentException("密码不能为空", nameof(password));
            }

            return BCrypt.Net.BCrypt.HashPassword(password, BcryptWorkFactor);
        }

        /// <summary>
        /// 验证密码是否匹配 BCrypt 哈希（工具方法）。
        /// </summary>
        /// <param name="password">明文密码。</param>
        /// <param name="hash">BCrypt 哈希字符串。</param>
        /// <returns>是否匹配。</returns>
        public static bool VerifyPassword(string password, string hash)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(hash))
            {
                return false;
            }

            try
            {
                return BCrypt.Net.BCrypt.Verify(password, hash);
            }
            catch
            {
                return false;
            }
        }

        // ═══════════════════════════════════════════════════════════════
        // 登录失败保护
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 检查账户锁定状态。
        /// </summary>
        /// <param name="username">用户名。</param>
        /// <returns>剩余锁定秒数（0 表示未锁定）。</returns>
        private static int CheckLockStatus(string username)
        {
            if (!_failureTrackers.TryGetValue(username, out var tracker) || tracker == null)
            {
                return 0;
            }

            // 检查失败窗口是否过期
            if ((DateTime.UtcNow - tracker.FirstFailureAt).TotalSeconds > FailureWindowSeconds)
            {
                // 窗口过期，重置
                _failureTrackers.TryRemove(username, out _);
                return 0;
            }

            if (tracker.LockUntil == null)
            {
                return 0;
            }

            var remaining = (tracker.LockUntil.Value - DateTime.UtcNow).TotalSeconds;

            if (remaining <= 0)
            {
                // 锁定已过期，重置失败计数
                _failureTrackers.TryRemove(username, out _);
                return 0;
            }

            return (int)Math.Ceiling(remaining);
        }

        /// <summary>
        /// 记录登录失败。
        /// </summary>
        /// <param name="username">用户名。</param>
        /// <returns>当前失败次数。</returns>
        private static int RecordLoginFailure(string username)
        {
            var tracker = _failureTrackers.GetOrAdd(username, _ => new LoginFailureTracker
            {
                FailureCount = 0,
                FirstFailureAt = DateTime.UtcNow
            });

            // 检查窗口是否过期
            if ((DateTime.UtcNow - tracker.FirstFailureAt).TotalSeconds > FailureWindowSeconds)
            {
                // 窗口过期，重置
                tracker.FailureCount = 0;
                tracker.FirstFailureAt = DateTime.UtcNow;
                tracker.LockUntil = null;
            }

            tracker.FailureCount++;

            // 达到最大失败次数，锁定账户
            if (tracker.FailureCount >= MaxLoginFailures)
            {
                tracker.LockUntil = DateTime.UtcNow.AddSeconds(LockDurationSeconds);
            }

            return tracker.FailureCount;
        }

        /// <summary>
        /// 重置登录失败计数。
        /// </summary>
        /// <param name="username">用户名。</param>
        private static void ResetLoginFailures(string username)
        {
            _failureTrackers.TryRemove(username, out _);
        }

        // ═══════════════════════════════════════════════════════════════
        // 辅助方法
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 通过角色 ID 查找角色信息。
        /// 使用 IServiceProvider 创建 scope 解析 AppDbContext（因为 AuthService 是 Scoped）。
        /// </summary>
        /// <param name="roleId">角色 ID。</param>
        /// <returns>角色模型；找不到返回 null。</returns>
        private async Task<Role?> GetRoleAsync(string roleId)
        {
            if (string.IsNullOrEmpty(roleId))
            {
                return null;
            }

            try
            {
                using var scope = _serviceProvider.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var roleEntity = await dbContext.Roles
                    .AsNoTracking()
                    .FirstOrDefaultAsync(r => r.Id == roleId);

                if (roleEntity == null)
                {
                    return null;
                }

                return new Role
                {
                    Id = roleEntity.Id,
                    Name = roleEntity.Name,
                    Level = roleEntity.Level,
                    Description = roleEntity.Description
                };
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "查找角色异常: RoleId={RoleId}", roleId);
                return null;
            }
        }

        /// <summary>
        /// 将 UserEntity 转换为 UserInfo 模型。
        /// </summary>
        /// <param name="entity">用户实体。</param>
        /// <returns>用户信息模型。</returns>
        private static UserInfo ConvertEntityToUserInfo(UserEntity entity)
        {
            return new UserInfo
            {
                Id = entity.Id,
                Username = entity.Username,
                PasswordHash = entity.PasswordHash,
                RoleId = entity.RoleId,
                AreaRestriction = entity.AreaRestriction,
                Phone = entity.Phone,
                CreatedAt = DateTime.TryParse(entity.CreatedAt, out var createdAt) ? createdAt : null,
                LastLoginAt = DateTime.TryParse(entity.LastLoginAt, out var lastLogin) ? lastLogin : null,
                UserType = entity.RoleId == "admin" || entity.RoleId == "0"
                    ? UserType.Admin
                    : UserType.Normal
            };
        }
    }
}
