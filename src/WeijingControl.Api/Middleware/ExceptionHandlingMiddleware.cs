using System;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Serilog;

namespace WeijingControl.Api.Middleware
{
    /// <summary>
    /// 全局异常处理中间件 — 捕获所有未处理异常并返回统一错误格式。
    /// 
    /// 响应格式：{ code: 500, data: null, message: "Internal Server Error" }
    /// 开发环境包含异常详情。
    /// </summary>
    public class ExceptionHandlingMiddleware
    {
        private readonly RequestDelegate _next;

        /// <summary>
        /// 构造异常处理中间件。
        /// </summary>
        /// <param name="next">下一个中间件委托。</param>
        public ExceptionHandlingMiddleware(RequestDelegate next)
        {
            _next = next ?? throw new ArgumentNullException(nameof(next));
        }

        /// <summary>
        /// 中间件执行 — try-catch 包裹后续管道，捕获未处理异常。
        /// </summary>
        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                await HandleExceptionAsync(context, ex);
            }
        }

        /// <summary>
        /// 处理异常并返回统一错误响应。
        /// </summary>
        /// <param name="context">HTTP 上下文。</param>
        /// <param name="exception">异常实例。</param>
        private static async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            var statusCode = exception switch
            {
                ArgumentException => HttpStatusCode.BadRequest,
                UnauthorizedAccessException => HttpStatusCode.Unauthorized,
                InvalidOperationException => HttpStatusCode.BadRequest,
                _ => HttpStatusCode.InternalServerError
            };

            var message = statusCode == HttpStatusCode.InternalServerError
                ? "Internal Server Error"
                : exception.Message;

            // Serilog 记录异常详情（包含堆栈跟踪）
            Log.Error(exception, "未处理异常: {ExceptionType} - {Message}", exception.GetType().Name, exception.Message);

            // 构建统一错误响应
            var response = new
            {
                code = (int)statusCode,
                data = (object?)null,
                message = message
            };

            context.Response.ContentType = "application/json";
            context.Response.StatusCode = (int)statusCode;

            var jsonOptions = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };

            var json = JsonSerializer.Serialize(response, jsonOptions);
            await context.Response.WriteAsync(json);
        }
    }
}
