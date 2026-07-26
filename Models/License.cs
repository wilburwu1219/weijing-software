using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace KnxDebugger.Models
{
    /// <summary>
    /// 授权模式枚举
    /// </summary>
    public enum AuthorizationMode
    {
        /// <summary>本地永久授权</summary>
        Local,
        /// <summary>远程授权（预留）</summary>
        Remote,
        /// <summary>试用授权（预留）</summary>
        Trial
    }

    /// <summary>
    /// 授权信息 DTO —— 表示一次授权校验的结果，供 UI 只读展示。
    /// </summary>
    public class License
    {
        /// <summary>是否有效</summary>
        [JsonProperty("isValid")]
        public bool IsValid { get; set; } = true;

        /// <summary>授权模式</summary>
        [JsonProperty("mode")]
        public AuthorizationMode Mode { get; set; } = AuthorizationMode.Local;

        /// <summary>授权 ID（LicenseKey）</summary>
        [JsonProperty("licenseId")]
        public string LicenseId { get; set; } = string.Empty;

        /// <summary>授权对象（客户名）</summary>
        [JsonProperty("licensedTo")]
        public string LicensedTo { get; set; } = string.Empty;

        /// <summary>签发时间</summary>
        [JsonProperty("issuedAt")]
        public DateTime? IssuedAt { get; set; } = null;

        /// <summary>过期时间（null 表示永久）</summary>
        [JsonProperty("expiresAt")]
        public DateTime? ExpiresAt { get; set; } = null;

        /// <summary>最大设备点位数（null 表示不限）</summary>
        [JsonProperty("maxDevicePoints")]
        public int? MaxDevicePoints { get; set; } = null;

        /// <summary>已启用的功能特性列表（"*" 表示全部）</summary>
        [JsonProperty("enabledFeatures")]
        public List<string> EnabledFeatures { get; set; } = new List<string> { "*" };

        /// <summary>校验消息 / 提示</summary>
        [JsonProperty("message")]
        public string Message { get; set; } = string.Empty;
    }
}
