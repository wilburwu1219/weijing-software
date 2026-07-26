using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using WeijingControl.Core.Models;
using WeijingControl.Core.Storage;

namespace WeijingControl.Core.Services
{
    /// <summary>
    /// JWT 令牌服务 — 负责令牌的生成、验证和刷新。
    /// 使用 HS256 对称签名算法，Claims 包含 Sub（用户 ID）、Name（用户名）、Role（角色名）、Level（权限级别）。
    /// 配置通过 ConfigService.GetJwtConfig() 获取，支持热重载。
    /// </summary>
    public class JwtTokenService
    {
        private readonly ConfigService _configService;
        private readonly ILogger<JwtTokenService>? _logger;

        /// <summary>JWT 安全令牌处理器（线程安全，可复用）</summary>
        private readonly JwtSecurityTokenHandler _tokenHandler = new JwtSecurityTokenHandler();

        /// <summary>
        /// 构造 JWT 令牌服务。
        /// </summary>
        /// <param name="configService">配置服务（提供 JWT 配置）。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public JwtTokenService(
            ConfigService configService,
            ILogger<JwtTokenService>? logger = null)
        {
            _configService = configService ?? throw new ArgumentNullException(nameof(configService));
            _logger = logger;
        }

        /// <summary>
        /// 生成 JWT 令牌。
        /// </summary>
        /// <param name="user">用户信息。</param>
        /// <param name="role">用户角色（可空，访客级别）。</param>
        /// <returns>JWT 令牌字符串。</returns>
        public string GenerateToken(UserInfo user, Role? role = null)
        {
            if (user == null) throw new ArgumentNullException(nameof(user));

            var (secretKey, issuer, audience, expireHours) = _configService.GetJwtConfig();

            if (string.IsNullOrEmpty(secretKey))
            {
                // 兜底默认密钥（仅开发环境，生产环境必须在 appsettings.json 中配置）
                secretKey = "WeijingControl_Default_Secret_Key_2024_Min32Chars!";
                _logger?.LogWarning("JWT SecretKey 未配置，使用默认密钥（仅限开发环境）");
            }

            var keyBytes = Encoding.UTF8.GetBytes(secretKey);
            if (keyBytes.Length < 32)
            {
                // 密钥长度不足 256 位（32 字节），自动补齐
                var padded = new byte[32];
                Array.Copy(keyBytes, padded, Math.Min(keyBytes.Length, 32));
                keyBytes = padded;
            }

            var securityKey = new SymmetricSecurityKey(keyBytes);
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            // 构建 Claims
            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id),
                new Claim(JwtRegisteredClaimNames.Name, user.Username),
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Name, user.Username),
            };

            // 角色信息
            var roleName = role?.Name ?? "Guest";
            var roleLevel = role?.Level ?? 2; // 默认访客级别

            claims.Add(new Claim(ClaimTypes.Role, roleName));
            claims.Add(new Claim("role_level", roleLevel.ToString()));

            // 用户类型
            claims.Add(new Claim("user_type", user.UserType.ToString()));

            // 区域限制
            if (!string.IsNullOrEmpty(user.AreaRestriction))
            {
                claims.Add(new Claim("area_restriction", user.AreaRestriction));
            }

            // 令牌过期时间
            var now = DateTime.UtcNow;
            var expires = now.AddHours(expireHours > 0 ? expireHours : 24);

            // JWT Payload
            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(claims),
                Issuer = issuer,
                Audience = audience,
                NotBefore = now,
                Expires = expires,
                SigningCredentials = credentials
            };

            var token = _tokenHandler.CreateToken(tokenDescriptor);
            var tokenString = _tokenHandler.WriteToken(token);

            _logger?.LogDebug("JWT 令牌已生成: User={User}, Role={Role}, Expires={Expires}",
                user.Username, roleName, expires);

            return tokenString;
        }

        /// <summary>
        /// 验证 JWT 令牌并返回 ClaimsPrincipal。
        /// </summary>
        /// <param name="token">JWT 令牌字符串。</param>
        /// <returns>验证成功返回 ClaimsPrincipal；失败返回 null。</returns>
        public ClaimsPrincipal? ValidateToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return null;
            }

            try
            {
                var (secretKey, issuer, audience, _) = _configService.GetJwtConfig();

                if (string.IsNullOrEmpty(secretKey))
                {
                    secretKey = "WeijingControl_Default_Secret_Key_2024_Min32Chars!";
                }

                var keyBytes = Encoding.UTF8.GetBytes(secretKey);
                if (keyBytes.Length < 32)
                {
                    var padded = new byte[32];
                    Array.Copy(keyBytes, padded, Math.Min(keyBytes.Length, 32));
                    keyBytes = padded;
                }

                var securityKey = new SymmetricSecurityKey(keyBytes);

                var validationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = issuer,
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = securityKey,
                    ClockSkew = TimeSpan.FromMinutes(1) // 允许 1 分钟时钟偏差
                };

                var principal = _tokenHandler.ValidateToken(token, validationParameters, out var validatedToken);

                _logger?.LogDebug("JWT 令牌验证成功");

                return principal;
            }
            catch (SecurityTokenExpiredException)
            {
                _logger?.LogWarning("JWT 令牌已过期");
                return null;
            }
            catch (SecurityTokenInvalidSignatureException)
            {
                _logger?.LogWarning("JWT 令牌签名无效");
                return null;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "JWT 令牌验证异常");
                return null;
            }
        }

        /// <summary>
        /// 从令牌中提取用户 ID。
        /// </summary>
        /// <param name="token">JWT 令牌字符串。</param>
        /// <returns>用户 ID；无效令牌返回 null。</returns>
        public string? GetUserIdFromToken(string token)
        {
            var principal = ValidateToken(token);
            return principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                   ?? principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        }

        /// <summary>
        /// 从令牌中提取用户名。
        /// </summary>
        /// <param name="token">JWT 令牌字符串。</param>
        /// <returns>用户名；无效令牌返回 null。</returns>
        public string? GetUsernameFromToken(string token)
        {
            var principal = ValidateToken(token);
            return principal?.FindFirst(ClaimTypes.Name)?.Value
                   ?? principal?.FindFirst(JwtRegisteredClaimNames.Name)?.Value;
        }

        /// <summary>
        /// 从令牌中提取角色名称。
        /// </summary>
        /// <param name="token">JWT 令牌字符串。</param>
        /// <returns>角色名称；无效令牌返回 null。</returns>
        public string? GetRoleFromToken(string token)
        {
            var principal = ValidateToken(token);
            return principal?.FindFirst(ClaimTypes.Role)?.Value;
        }

        /// <summary>
        /// 从令牌中提取权限级别。
        /// </summary>
        /// <param name="token">JWT 令牌字符串。</param>
        /// <returns>权限级别（0=管理员, 1=操作员, 2=访客）；无效令牌返回 -1。</returns>
        public int GetLevelFromToken(string token)
        {
            var principal = ValidateToken(token);
            var levelStr = principal?.FindFirst("role_level")?.Value;
            return int.TryParse(levelStr, out var level) ? level : -1;
        }

        /// <summary>
        /// 刷新令牌 — 验证旧令牌有效后生成新令牌。
        /// 如果旧令牌已过期但仍在刷新窗口内（过期后 30 分钟），允许刷新。
        /// </summary>
        /// <param name="oldToken">旧 JWT 令牌字符串。</param>
        /// <param name="user">用户信息。</param>
        /// <param name="role">用户角色（可空）。</param>
        /// <returns>新 JWT 令牌字符串；验证失败返回 null。</returns>
        public string? RefreshToken(string oldToken, UserInfo user, Role? role = null)
        {
            // 先尝试常规验证
            var principal = ValidateToken(oldToken);

            if (principal == null)
            {
                // 尝试宽容验证（忽略过期时间），检查是否在刷新窗口内
                principal = ValidateTokenIgnoreExpiry(oldToken);

                if (principal == null)
                {
                    _logger?.LogWarning("令牌刷新失败 — 令牌无效");
                    return null;
                }

                // 检查是否在刷新窗口内（过期后 30 分钟）
                var expClaim = principal.FindFirst(JwtRegisteredClaimNames.Exp)?.Value;
                if (long.TryParse(expClaim, out var expUnix))
                {
                    var expTime = DateTimeOffset.FromUnixTimeSeconds(expUnix).UtcDateTime;
                    if (DateTime.UtcNow - expTime > TimeSpan.FromMinutes(30))
                    {
                        _logger?.LogWarning("令牌刷新失败 — 已超过刷新窗口");
                        return null;
                    }
                }
            }

            // 验证令牌中的用户 ID 与当前用户匹配
            var tokenUserId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
                              ?? principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

            if (tokenUserId != user.Id)
            {
                _logger?.LogWarning("令牌刷新失败 — 用户 ID 不匹配: TokenUser={TokenUser}, CurrentUser={CurrentUser}",
                    tokenUserId, user.Id);
                return null;
            }

            // 生成新令牌
            var newToken = GenerateToken(user, role);
            _logger?.LogInformation("令牌已刷新: User={User}", user.Username);

            return newToken;
        }

        /// <summary>
        /// 宽容验证令牌 — 忽略过期时间，仅验证签名和 Issuer/Audience。
        /// </summary>
        /// <param name="token">JWT 令牌字符串。</param>
        /// <returns>ClaimsPrincipal；无效返回 null。</returns>
        private ClaimsPrincipal? ValidateTokenIgnoreExpiry(string token)
        {
            try
            {
                var (secretKey, issuer, audience, _) = _configService.GetJwtConfig();

                if (string.IsNullOrEmpty(secretKey))
                {
                    secretKey = "WeijingControl_Default_Secret_Key_2024_Min32Chars!";
                }

                var keyBytes = Encoding.UTF8.GetBytes(secretKey);
                if (keyBytes.Length < 32)
                {
                    var padded = new byte[32];
                    Array.Copy(keyBytes, padded, Math.Min(keyBytes.Length, 32));
                    keyBytes = padded;
                }

                var securityKey = new SymmetricSecurityKey(keyBytes);

                var validationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = issuer,
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateLifetime = false, // 忽略过期
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = securityKey,
                    ClockSkew = TimeSpan.Zero
                };

                return _tokenHandler.ValidateToken(token, validationParameters, out _);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "宽容验证令牌异常");
                return null;
            }
        }
    }
}
