using System.Collections.Generic;

namespace WeijingControl.Api.Models
{
    /// <summary>
    /// 统一 API 响应包装 — 所有 API 端点统一返回 { code, data, message } 格式。
    /// </summary>
    /// <typeparam name="T">数据载荷类型。</typeparam>
    public class ApiResponse<T>
    {
        /// <summary>状态码（200=成功, 4xx=客户端错误, 5xx=服务器错误）</summary>
        public int Code { get; set; }

        /// <summary>数据载荷（错误时为 null）</summary>
        public T? Data { get; set; }

        /// <summary>消息描述</summary>
        public string Message { get; set; } = "success";

        /// <summary>
        /// 创建成功响应。
        /// </summary>
        /// <param name="data">数据载荷。</param>
        /// <param name="message">消息描述。</param>
        /// <returns>成功响应实例。</returns>
        public static ApiResponse<T> Success(T data, string message = "success")
        {
            return new ApiResponse<T>
            {
                Code = 200,
                Data = data,
                Message = message
            };
        }

        /// <summary>
        /// 创建错误响应。
        /// </summary>
        /// <param name="code">错误状态码。</param>
        /// <param name="message">错误消息。</param>
        /// <returns>错误响应实例。</returns>
        public static ApiResponse<T> Error(int code, string message)
        {
            return new ApiResponse<T>
            {
                Code = code,
                Data = default,
                Message = message
            };
        }
    }

    /// <summary>
    /// 非泛型 API 响应工厂 — 用于无数据载荷的响应。
    /// </summary>
    public static class ApiResponse
    {
        /// <summary>创建成功响应（无数据载荷）。</summary>
        public static ApiResponse<object> Success(string message = "success")
        {
            return new ApiResponse<object>
            {
                Code = 200,
                Data = null,
                Message = message
            };
        }

        /// <summary>创建错误响应（无数据载荷）。</summary>
        public static ApiResponse<object> Error(int code, string message)
        {
            return new ApiResponse<object>
            {
                Code = code,
                Data = null,
                Message = message
            };
        }
    }

    /// <summary>
    /// 分页结果泛型类。
    /// </summary>
    /// <typeparam name="T">数据项类型。</typeparam>
    public class PagedResult<T>
    {
        /// <summary>数据列表</summary>
        public List<T> Items { get; set; } = new List<T>();

        /// <summary>总记录数</summary>
        public int Total { get; set; }

        /// <summary>当前页码（从 1 开始）</summary>
        public int Page { get; set; }

        /// <summary>每页条数</summary>
        public int PageSize { get; set; }

        /// <summary>总页数</summary>
        public int TotalPages => PageSize > 0 ? (Total + PageSize - 1) / PageSize : 0;
    }
}
