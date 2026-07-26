using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WeijingControl.Api.Models;
using WeijingControl.Api.Models.Dto;
using WeijingControl.Core.Services;

namespace WeijingControl.Api.Controllers
{
    /// <summary>
    /// 认证授权 API — 提供用户登录、登出、修改密码、获取用户信息和令牌刷新功能。
    /// 
    /// 端点：
    /// - POST   /api/auth/login          — 用户登录（返回 JWT 令牌）
    /// - POST   /api/auth/logout         — 用户登出（记录审计日志）
    /// - POST   /api/auth/changePassword — 修改密码（需认证）
    /// - GET    /api/auth/userInfo       — 获取当前用户信息（需认证）
    /// - POST   /api/auth/refreshToken   — 刷新 JWT 令牌
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly JwtTokenService _jwtTokenService;
        private readonly ILogger<AuthController> _logger;

        /// <summary>
        /// 构造认证授权控制器。
        /// </summary>
        /// <param name="serviceProvider">服务提供者（用于解析 Scoped AuthService）。</param>
        /// <param name="jwtTokenService">JWT 令牌服务（Singleton）。</param>
        /// <param name="logger">日志记录器。</param>
        public AuthController(
            IServiceProvider serviceProvider,
            JwtTokenService jwtTokenService,
            ILogger<AuthController> logger)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _jwtTokenService = jwtTokenService ?? throw new ArgumentNullException(nameof(jwtTokenService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 用户登录 — 验证用户名密码并返回 JWT 令牌。
        /// 无需认证，公开端点。
        /// </summary>
        /// <param name="request">登录请求（用户名 + 密码）。</param>
        /// <returns>登录响应（包含 JWT 令牌和用户信息）。</returns>
        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<ApiResponse<LoginResponse>> Login([FromBody] LoginRequest request)
        {
            if (request == null
                || string.IsNullOrWhiteSpace(request.Username)
                || string.IsNullOrWhiteSpace(request.Password))
            {
                return ApiResponse<LoginResponse>.Error(400, "用户名和密码不能为空");
            }

            // 解析客户端 IP 地址
            var ipAddress = GetClientIpAddress();

            // AuthService 是 Scoped 生命周期，通过 IServiceProvider 创建 scope 解析
            using var scope = _serviceProvider.CreateScope();
            var authService = scope.ServiceProvider.GetRequiredService<AuthService>();

            var authResult = await authService.LoginAsync(request.Username, request.Password, ipAddress);

            if (!authResult.Success)
            {
                _logger.LogWarning("登录失败: User={User}, Reason={Reason}",
                    request.Username, authResult.ErrorMessage);

                var errorCode = authResult.LockRemainingSeconds > 0 ? 423 : 401;
                return ApiResponse<LoginResponse>.Error(errorCode, authResult.ErrorMessage ?? "认证失败");
            }

            // 构建登录响应
            var response = new LoginResponse
            {
                Token = authResult.Token ?? string.Empty,
                UserId = authResult.User?.Id ?? string.Empty,
                Username = authResult.User?.Username ?? string.Empty,
                Role = authResult.Role?.Name ?? "Guest",
                Level = authResult.Role?.Level ?? 2,
                ExpiresAt = DateTime.UtcNow.AddHours(24)
            };

            _logger.LogInformation("用户登录成功: User={User}, Role={Role}",
                response.Username, response.Role);

            return ApiResponse<LoginResponse>.Success(response);
        }

        /// <summary>
        /// 用户登出 — 记录审计日志。
        /// JWT 是无状态令牌，登出仅记录审计日志，不主动使令牌失效。
        /// </summary>
        /// <returns>登出结果。</returns>
        [HttpPost("logout")]
        [Authorize]
        public async Task<ApiResponse<object>> Logout()
        {
            var userId = HttpContext.Items["UserId"]?.ToString() ?? string.Empty;
            var username = HttpContext.Items["Username"]?.ToString() ?? string.Empty;
            var ipAddress = GetClientIpAddress();

            if (string.IsNullOrEmpty(userId))
            {
                return ApiResponse<object>.Error(401, "未认证");
            }

            using var scope = _serviceProvider.CreateScope();
            var authService = scope.ServiceProvider.GetRequiredService<AuthService>();

            await authService.LogoutAsync(userId, username, ipAddress);

            _logger.LogInformation("用户登出: User={User}", username);

            return ApiResponse<object>.Success("登出成功");
        }

        /// <summary>
        /// 修改密码 — 验证旧密码后更新 BCrypt 哈希。
        /// 需要认证。
        /// </summary>
        /// <param name="request">修改密码请求（旧密码 + 新密码）。</param>
        /// <returns>修改结果。</returns>
        [HttpPost("changePassword")]
        [Authorize]
        public async Task<ApiResponse<object>> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            if (request == null
                || string.IsNullOrWhiteSpace(request.OldPassword)
                || string.IsNullOrWhiteSpace(request.NewPassword))
            {
                return ApiResponse<object>.Error(400, "旧密码和新密码不能为空");
            }

            if (request.NewPassword.Length < 6)
            {
                return ApiResponse<object>.Error(400, "新密码长度不能少于 6 位");
            }

            var userId = HttpContext.Items["UserId"]?.ToString() ?? string.Empty;
            if (string.IsNullOrEmpty(userId))
            {
                return ApiResponse<object>.Error(401, "未认证");
            }

            using var scope = _serviceProvider.CreateScope();
            var authService = scope.ServiceProvider.GetRequiredService<AuthService>();

            var success = await authService.ChangePasswordAsync(userId, request.OldPassword, request.NewPassword);

            if (!success)
            {
                return ApiResponse<object>.Error(400, "密码修改失败，请检查旧密码是否正确");
            }

            _logger.LogInformation("密码修改成功: UserId={UserId}", userId);

            return ApiResponse<object>.Success("密码修改成功");
        }

        /// <summary>
        /// 获取当前登录用户信息。
        /// 需要认证。
        /// </summary>
        /// <returns>用户信息（包含角色）。</returns>
        [HttpGet("userInfo")]
        [Authorize]
        public async Task<ApiResponse<object>> UserInfo()
        {
            var userId = HttpContext.Items["UserId"]?.ToString() ?? string.Empty;
            if (string.IsNullOrEmpty(userId))
            {
                return ApiResponse<object>.Error(401, "未认证");
            }

            using var scope = _serviceProvider.CreateScope();
            var authService = scope.ServiceProvider.GetRequiredService<AuthService>();

            var result = await authService.GetUserWithRoleAsync(userId);

            if (result == null)
            {
                return ApiResponse<object>.Error(404, "用户不存在");
            }

            var (user, role) = result.Value;

            return ApiResponse<object>.Success(new
            {
                id = user.Id,
                username = user.Username,
                roleId = user.RoleId,
                role = role?.Name ?? "Guest",
                level = role?.Level ?? 2,
                userType = user.UserType.ToString(),
                areaRestriction = user.AreaRestriction,
                phone = user.Phone,
                createdAt = user.CreatedAt,
                lastLoginAt = user.LastLoginAt
            });
        }

        /// <summary>
        /// 刷新 JWT 令牌 — 验证旧令牌有效后生成新令牌。
        /// 支持在令牌过期后 30 分钟内的刷新窗口。
        /// </summary>
        /// <returns>新的 JWT 令牌。</returns>
        [HttpPost("refreshToken")]
        [Authorize]
        public async Task<ApiResponse<LoginResponse>> RefreshToken()
        {
            // 从 Authorization Header 获取当前令牌
            var authHeader = HttpContext.Request.Headers["Authorization"].FirstOrDefault();
            if (authHeader == null || !authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return ApiResponse<LoginResponse>.Error(401, "缺少认证令牌");
            }

            var oldToken = authHeader.Substring("Bearer ".Length).Trim();
            var userId = HttpContext.Items["UserId"]?.ToString() ?? string.Empty;

            if (string.IsNullOrEmpty(userId))
            {
                return ApiResponse<LoginResponse>.Error(401, "未认证");
            }

            // 获取用户信息和角色
            using var scope = _serviceProvider.CreateScope();
            var authService = scope.ServiceProvider.GetRequiredService<AuthService>();

            var result = await authService.GetUserWithRoleAsync(userId);
            if (result == null)
            {
                return ApiResponse<LoginResponse>.Error(404, "用户不存在");
            }

            var (user, role) = result.Value;

            // 刷新令牌
            var newToken = _jwtTokenService.RefreshToken(oldToken, user, role);

            if (string.IsNullOrEmpty(newToken))
            {
                _logger.LogWarning("令牌刷新失败: UserId={UserId}", userId);
                return ApiResponse<LoginResponse>.Error(401, "令牌刷新失败，请重新登录");
            }

            var response = new LoginResponse
            {
                Token = newToken,
                UserId = user.Id,
                Username = user.Username,
                Role = role?.Name ?? "Guest",
                Level = role?.Level ?? 2,
                ExpiresAt = DateTime.UtcNow.AddHours(24)
            };

            _logger.LogInformation("令牌刷新成功: User={User}", user.Username);

            return ApiResponse<LoginResponse>.Success(response);
        }

        /// <summary>
        /// 获取客户端 IP 地址（支持反向代理场景）。
        /// </summary>
        /// <returns>客户端 IP 地址字符串。</returns>
        private string GetClientIpAddress()
        {
            // 优先从 X-Forwarded-For 获取（反向代理场景）
            var forwardedFor = HttpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrEmpty(forwardedFor))
            {
                // X-Forwarded-For 可能包含多个 IP，取第一个
                var ips = forwardedFor.Split(',', StringSplitOptions.RemoveEmptyEntries);
                if (ips.Length > 0)
                {
                    return ips[0].Trim();
                }
            }

            return HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        }
    }
}
