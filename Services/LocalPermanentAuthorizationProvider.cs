using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using KnxDebugger.Models;
using Newtonsoft.Json;

namespace KnxDebugger.Services
{
    /// <summary>
    /// 本地永久授权 Provider —— 本次交付唯一实现。
    /// 无过期时间，全功能开启；若本地 license.json 不存在则自动生成一份默认授权。
    /// </summary>
    public class LocalPermanentAuthorizationProvider : IAuthorizationProvider
    {
        public AuthorizationMode Mode => AuthorizationMode.Local;

        /// <summary>
        /// 校验授权 —— 从 license.json 读取；若不存在则生成默认的本地永久授权。
        /// </summary>
        public Task<License> ValidateAsync(CancellationToken ct = default)
        {
            try
            {
                if (File.Exists(ConfigPaths.LicenseJson))
                {
                    string json = File.ReadAllText(ConfigPaths.LicenseJson, Encoding.UTF8);
                    var lic = JsonConvert.DeserializeObject<License>(json);
                    if (lic != null)
                    {
                        lic.IsValid = true;
                        lic.Mode = AuthorizationMode.Local;
                        if (string.IsNullOrEmpty(lic.Message))
                            lic.Message = "本地永久授权";
                        return Task.FromResult(lic);
                    }
                }
            }
            catch
            {
                // ignore, fall through to default
            }

            var defaultLic = new License
            {
                IsValid = true,
                Mode = AuthorizationMode.Local,
                LicenseId = "LOCAL-PERMANENT-" + Guid.NewGuid().ToString("N").Substring(0, 12).ToUpper(),
                LicensedTo = "本地永久版用户",
                IssuedAt = DateTime.Now,
                ExpiresAt = null,
                MaxDevicePoints = null,
                EnabledFeatures = new List<string> { "*" },
                Message = "本地永久授权，全功能可用"
            };

            TrySaveLicense(defaultLic);
            return Task.FromResult(defaultLic);
        }

        /// <summary>本地永久授权的刷新等价于重新校验</summary>
        public Task<License> RefreshAsync(CancellationToken ct = default)
        {
            return ValidateAsync(ct);
        }

        private static void TrySaveLicense(License license)
        {
            try
            {
                Directory.CreateDirectory(ConfigPaths.ConfigDir);
                string json = JsonConvert.SerializeObject(license, Formatting.Indented);
                File.WriteAllText(ConfigPaths.LicenseJson, json, Encoding.UTF8);
            }
            catch
            {
                // 忽略
            }
        }
    }
}
