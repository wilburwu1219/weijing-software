using System;
using Newtonsoft.Json;

namespace KnxDebugger.Models
{
    /// <summary>
    /// 记住我 —— 存储于 %LOCALAPPDATA%/WeijingControl/config/session.json。
    /// 仅保存用户名与"是否记住"标记，绝不保存密码。
    /// </summary>
    public class SessionInfo
    {
        /// <summary>上次登录成功的用户名</summary>
        [JsonProperty("lastUserName")]
        public string LastUserName { get; set; } = string.Empty;

        /// <summary>是否勾选"记住我"</summary>
        [JsonProperty("rememberMe")]
        public bool RememberMe { get; set; } = false;

        /// <summary>上次登录时间</summary>
        [JsonProperty("lastLoginAt")]
        public DateTime LastLoginAt { get; set; } = DateTime.MinValue;
    }
}
