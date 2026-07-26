using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using KnxDebugger.Models;
using Newtonsoft.Json;

namespace KnxDebugger.Services
{
    /// <summary>
    /// 登录/登出/失败锁定/记住我 服务。
    /// - 复用 UserManagementPage 已经在维护的 users.json；如首次启动没有则内置 admin/admin。
    /// - 失败 3 次锁定 30 秒（内存态，不持久化）。
    /// - "记住我" 仅存用户名到 session.json（明文）。
    /// </summary>
    public class AuthService
    {
        private const int MaxFailBeforeLock = 3;
        private static readonly TimeSpan LockDuration = TimeSpan.FromSeconds(30);

        private readonly IAuthorizationProvider _authProvider;
        private int _failCount = 0;
        private DateTime? _lockUntil = null;

        /// <summary>当前授权信息（构造后由 App 调用 ValidateAuthorizationAsync 填充）</summary>
        public License CurrentLicense { get; private set; } = new License();

        /// <summary>当前登录的用户信息（登录成功后被设置；退出后清空）</summary>
        public UserInfo CurrentUser { get; private set; } = null;

        public AuthService(IAuthorizationProvider authProvider)
        {
            _authProvider = authProvider ?? new LocalPermanentAuthorizationProvider();
        }

        /// <summary>
        /// 校验授权并缓存到 CurrentLicense。由 App.OnStartup 在显示 LoginWindow 之前调用。
        /// </summary>
        public async Task<License> ValidateAuthorizationAsync()
        {
            CurrentLicense = await _authProvider.ValidateAsync();
            return CurrentLicense;
        }

        /// <summary>
        /// 是否处于失败锁定状态。
        /// </summary>
        public bool IsLocked()
        {
            if (_lockUntil == null) return false;
            if (DateTime.Now >= _lockUntil.Value)
            {
                // 锁定过期，自动清零
                _lockUntil = null;
                _failCount = 0;
                return false;
            }
            return true;
        }

        /// <summary>
        /// 距离解锁剩余秒数（IsLocked=false 时返回 0）。
        /// </summary>
        public int GetLockRemainingSeconds()
        {
            if (_lockUntil == null) return 0;
            var remaining = _lockUntil.Value - DateTime.Now;
            if (remaining <= TimeSpan.Zero) return 0;
            return (int)Math.Ceiling(remaining.TotalSeconds);
        }

        /// <summary>
        /// 尝试登录 —— 返回 (成功?, 错误码)。错误码用于 UI 显示提示。
        /// 错误码：
        ///   "Locked"       — 被锁定
        ///   "EmptyInput"   — 用户名或密码为空
        ///   "BadCredentials" — 用户名或密码错误
        ///   ""             — 成功
        /// </summary>
        public Task<(bool ok, string errorCode)> LoginAsync(string username, string password)
        {
            if (IsLocked())
                return Task.FromResult((false, "Locked"));

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
                return Task.FromResult((false, "EmptyInput"));

            var users = LoadUsers();
            UserInfo matched = null;
            foreach (var u in users)
            {
                if (string.Equals(u.Username, username, StringComparison.Ordinal)
                    && u.Password == password)
                {
                    matched = u;
                    break;
                }
            }

            if (matched != null)
            {
                _failCount = 0;
                _lockUntil = null;
                CurrentUser = matched;
                return Task.FromResult((true, string.Empty));
            }

            _failCount++;
            if (_failCount >= MaxFailBeforeLock)
            {
                _lockUntil = DateTime.Now.Add(LockDuration);
            }

            return Task.FromResult((false, "BadCredentials"));
        }

        /// <summary>
        /// 登出 —— 清 CurrentUser。是否清 session.json 由 UI 决定。
        /// </summary>
        public void Logout()
        {
            CurrentUser = null;
        }

        /// <summary>
        /// 从 session.json 加载"记住我"信息（无则返回空对象）。
        /// </summary>
        public SessionInfo LoadRememberedUser()
        {
            try
            {
                if (File.Exists(ConfigPaths.SessionJson))
                {
                    string json = File.ReadAllText(ConfigPaths.SessionJson, Encoding.UTF8);
                    var s = JsonConvert.DeserializeObject<SessionInfo>(json);
                    if (s != null) return s;
                }
            }
            catch
            {
                // ignore
            }
            return new SessionInfo();
        }

        /// <summary>
        /// 保存"记住我"—— rememberMe=true 则持久化用户名；否则清空该字段。
        /// </summary>
        public void SaveRememberedUser(string username, bool rememberMe)
        {
            try
            {
                Directory.CreateDirectory(ConfigPaths.ConfigDir);
                var info = new SessionInfo
                {
                    LastUserName = rememberMe ? (username ?? string.Empty) : string.Empty,
                    RememberMe = rememberMe,
                    LastLoginAt = DateTime.Now
                };
                string json = JsonConvert.SerializeObject(info, Formatting.Indented);
                File.WriteAllText(ConfigPaths.SessionJson, json, Encoding.UTF8);
            }
            catch
            {
                // ignore
            }
        }

        // ===================== 内部：users.json 加载 =====================

        private List<UserInfo> LoadUsers()
        {
            try
            {
                if (File.Exists(ConfigPaths.UsersJson))
                {
                    string json = File.ReadAllText(ConfigPaths.UsersJson, Encoding.UTF8);
                    var list = JsonConvert.DeserializeObject<List<UserInfo>>(json);
                    if (list != null && list.Count > 0)
                    {
                        // 一次性迁移：旧版默认 admin/admin 升级为 admin/admin123。
                        // 用户已自行改过密码的（password != "admin"）不触碰。
                        bool migrated = false;
                        foreach (var u in list)
                        {
                            if (string.Equals(u.Username, "admin", StringComparison.Ordinal)
                                && u.Password == "admin")
                            {
                                u.Password = "admin123";
                                migrated = true;
                            }
                        }
                        if (migrated)
                        {
                            try
                            {
                                Directory.CreateDirectory(ConfigPaths.ConfigDir);
                                string updated = JsonConvert.SerializeObject(list, Formatting.Indented);
                                File.WriteAllText(ConfigPaths.UsersJson, updated, Encoding.UTF8);
                            }
                            catch
                            {
                                // ignore
                            }
                        }
                        return list;
                    }
                }
            }
            catch
            {
                // ignore
            }

            // 首次运行 —— 内置默认 admin 账号
            var seed = new List<UserInfo>
            {
                new UserInfo
                {
                    UserType = UserType.Admin,
                    Username = "admin",
                    Password = "admin123",
                    AreaRestriction = "全部区域",
                    Phone = string.Empty
                }
            };

            try
            {
                Directory.CreateDirectory(ConfigPaths.ConfigDir);
                string json = JsonConvert.SerializeObject(seed, Formatting.Indented);
                File.WriteAllText(ConfigPaths.UsersJson, json, Encoding.UTF8);
            }
            catch
            {
                // ignore
            }

            return seed;
        }
    }
}
