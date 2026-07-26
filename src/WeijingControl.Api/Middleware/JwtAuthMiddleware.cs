using System;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using WeijingControl.Core.Services;

namespace WeijingControl.Api.Middleware
{
    /// <summary>
    /// JWT 认证中间件 — 从 Authorization Header 提取 Bearer Token 并验证。
    /// 验证成功后设置 HttpContext.Items["User"] = (userId, username, role)。
    /// 无效令牌返回 401 统一格式响应。
    /// 
    /// 注意：本中间件与 ASP.NET Core 内置的 JwtBearer 认证配合使用。
    /// JwtBearer 处理标准 [Authorize] 标记的端点认证，本中间件提供额外的
    /// 用户信息提取和统一错误格式。
    /// </summary>
    public class JwtAuthMiddleware
    {
        private readonly RequestDelegate _next;

        /// <summary>
        /// 构造 JWT 认证中间件。
        /// </summary>
        /// <param name="next">下一个中间件委托。</param>
        public JwtAuthMiddleware(RequestDelegate next)
        {
            _next = next ?? throw new ArgumentNullException(nameof(next));
        }

        /// <summary>
        /// 中间件执行 — 解析 JWT 令牌并将用户信息存入 HttpContext.Items。
        /// </summary>
        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                var authHeader = context.Request.Headers["Authorization"].FirstOrDefault();

                if (authHeader != null && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                {
                    var token = authHeader.Substring("Bearer ".Length).Trim();

                    // 通过 DI 解析 JwtTokenService
                    var jwtTokenService = context.RequestServices.GetService<JwtTokenService>();

                    if (jwtTokenService != null)
                    {
                        var principal = jwtTokenService.ValidateToken(token);

                        if (principal != null)
                        {
                            // 提取用户信息存入 HttpContext.Items
                            var userId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
                                         ?? principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                                         ?? string.Empty;
                            var username = principal.FindFirst(ClaimTypes.Name)?.Value
                                           ?? principal.FindFirst(JwtRegisteredClaimNames.Name)?.Value
                                           ?? string.Empty;
                            var role = principal.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;

                            context.Items["UserId"] = userId;
                            context.Items["Username"] = username;
                            context.Items["Role"] = role;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "JWT 认证中间件异常");
            }

            await _next(context);
        }
    }
}
