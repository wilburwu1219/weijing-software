using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;

namespace WeijingControl.Core.Ets
{
    /// <summary>
    /// knxkeys 文件解密器 — 分层降级策略解密 ETS6 加密的 .knxkeys 文件。
    /// knxkeys 文件使用 XML Encryption (XMLEnc) 标准，AES-256-CBC 加密，PKCS7 填充。
    /// 密钥从用户密码通过 PBKDF2-SHA256 派生。
    /// </summary>
    /// <remarks>
    /// 降级策略（优先级从高到低）：
    /// 1. Falcon SDK API — 如果 Knx.Falcon.Sdk 提供 KeysFileReader/ProjectLoader，通过反射调用
    /// 2. 自行实现 AES-256-CBC 解密 — 解析 XML Encryption 节点，使用 PBKDF2 派生密钥
    /// 3. 兜底 — 返回不支持，提示用户使用明文 .knxproj 导入
    ///
    /// 当前状态：方案 1 和 2 待确认 Falcon SDK 能力后实现，IsSupported() 返回 false（兜底）。
    /// 后续 Sprint 补充完整实现。
    /// </remarks>
    public class KnxkeysDecryptor
    {
        private readonly ILogger<KnxkeysDecryptor>? _logger;
        private string? _unsupportedReason;

        /// <summary>
        /// 构造 knxkeys 解密器。
        /// </summary>
        /// <param name="logger">日志记录器（可空）。</param>
        public KnxkeysDecryptor(ILogger<KnxkeysDecryptor>? logger = null)
        {
            _logger = logger;
        }

        /// <summary>
        /// 检测当前环境是否支持 knxkeys 解密。
        /// </summary>
        /// <returns>支持返回 true；不支持返回 false（可通过 GetUnsupportedReason() 获取原因）。</returns>
        public bool IsSupported()
        {
            _unsupportedReason = null;

            // 方案 1：检测 Falcon SDK 是否提供 knxkeys 读取 API
            if (TryDetectFalconKeysApi())
            {
                _logger?.LogInformation("检测到 Falcon SDK knxkeys API 支持");
                return true;
            }

            // 方案 2：检测自行解密所需的环境（.NET AES + PBKDF2 始终可用）
            // 暂时未实现完整解密逻辑，标记为不支持
            // TODO: 后续 Sprint 实现 XML Encryption 解密
            // 如果需要启用自行解密，取消下面注释并实现 DecryptWithAes 方法
            // _logger?.LogInformation("使用内置 AES-256-CBC 解密");
            // return true;

            // 方案 3：兜底
            _unsupportedReason = "当前版本暂不支持 .knxkeys 加密文件解密。" +
                "请使用 ETS 导出明文 .knxproj 文件进行导入，" +
                "或等待后续版本支持 knxkeys 解密功能。";
            _logger?.LogWarning("knxkeys 解密不支持: {Reason}", _unsupportedReason);
            return false;
        }

        /// <summary>
        /// 获取不支持的原因（用于 UI 友好提示）。
        /// </summary>
        /// <returns>不支持原因字符串；如果支持则为空字符串。</returns>
        public string GetUnsupportedReason()
        {
            return _unsupportedReason ?? string.Empty;
        }

        /// <summary>
        /// 解密 knxkeys 文件。
        /// </summary>
        /// <param name="filePath">.knxkeys 文件路径。</param>
        /// <param name="password">ETS 项目密码。</param>
        /// <returns>解密后的 XML 字节流；不支持或解密失败返回 null。</returns>
        public byte[]? Decrypt(string filePath, string password)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                _logger?.LogError("knxkeys 文件不存在: {Path}", filePath);
                return null;
            }

            if (string.IsNullOrEmpty(password))
            {
                _logger?.LogError("knxkeys 解密密码为空");
                _unsupportedReason = "请提供 ETS 项目密码。";
                return null;
            }

            // 方案 1：尝试 Falcon SDK API
            var falconResult = TryDecryptWithFalcon(filePath, password);
            if (falconResult != null)
            {
                _logger?.LogInformation("Falcon SDK 解密 knxkeys 成功");
                return falconResult;
            }

            // 方案 2：尝试自行 AES 解密
            var aesResult = TryDecryptWithAes(filePath, password);
            if (aesResult != null)
            {
                _logger?.LogInformation("AES-256-CBC 解密 knxkeys 成功");
                return aesResult;
            }

            // 方案 3：兜底
            _logger?.LogWarning("knxkeys 解密失败，所有方案均不可用");
            return null;
        }

        /// <summary>
        /// 尝试检测 Falcon SDK 是否提供 knxkeys 读取 API。
        /// 通过反射检查 Knx.Falcon.Sdk 程序集中是否存在 KeysFileReader 或类似类型。
        /// </summary>
        /// <returns>检测到返回 true。</returns>
        private bool TryDetectFalconKeysApi()
        {
            try
            {
                // 尝试加载 Knx.Falcon.Sdk 程集
                var falconAssembly = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => a.GetName().Name == "Knx.Falcon.Sdk");

                if (falconAssembly == null)
                {
                    // 尝试通过类型名加载
                    falconAssembly = Assembly.Load("Knx.Falcon.Sdk");
                }

                if (falconAssembly == null)
                {
                    return false;
                }

                // 检查是否存在 KeysFileReader / ProjectLoader / KeyringReader 类型
                var keyTypes = new[] { "KeysFileReader", "KeyringReader", "ProjectLoader" };
                foreach (var typeName in keyTypes)
                {
                    var type = falconAssembly.GetTypes()
                        .FirstOrDefault(t => t.Name == typeName);
                    if (type != null)
                    {
                        _logger?.LogDebug("检测到 Falcon SDK 类型: {TypeName}", typeName);
                        return true;
                    }
                }

                return false;
            }
            catch
            {
                // Falcon SDK 未安装或无法加载
                return false;
            }
        }

        /// <summary>
        /// 尝试使用 Falcon SDK API 解密 knxkeys 文件。
        /// </summary>
        /// <param name="filePath">文件路径。</param>
        /// <param name="password">密码。</param>
        /// <returns>解密后的字节流；失败返回 null。</returns>
        private byte[]? TryDecryptWithFalcon(string filePath, string password)
        {
            try
            {
                // TODO: 确认 Falcon SDK API 后实现
                // 预期 API 形式（伪代码）：
                // var reader = new KeysFileReader(filePath, password);
                // var projectData = reader.ReadProject();
                // return Encoding.UTF8.GetBytes(projectData.ToXml());

                _logger?.LogDebug("Falcon SDK knxkeys API 尚未实现");
                return null;
            }
            catch (Exception ex)
            {
                _logger?.LogDebug(ex, "Falcon SDK 解密失败");
                return null;
            }
        }

        /// <summary>
        /// 尝试使用 AES-256-CBC 自行解密 knxkeys 文件。
        /// knxkeys 使用 XML Encryption 标准：
        /// - EncryptedData 节点包含加密内容和密钥信息
        /// - 密钥从密码通过 PBKDF2-SHA256 派生
        /// - 加密算法：AES-256-CBC，填充：PKCS7
        /// </summary>
        /// <param name="filePath">文件路径。</param>
        /// <param name="password">密码。</param>
        /// <returns>解密后的 XML 字节流；失败返回 null。</returns>
        private byte[]? TryDecryptWithAes(string filePath, string password)
        {
            try
            {
                // TODO: 后续 Sprint 实现完整的 XML Encryption 解密
                //
                // 实现步骤：
                // 1. 加载 knxkeys XML 文件
                // 2. 查找 EncryptedData 节点（命名空间: http://www.w3.org/2001/04/xmlenc#）
                // 3. 提取加密密钥信息（KeyInfo → EncryptedKey）
                // 4. 使用 PBKDF2-SHA256 从密码派生密钥：
                //    - Salt: 从 XML 中提取
                //    - Iterations: 从 XML 中提取（通常 10000）
                //    - KeySize: 256 bits
                // 5. 使用 AES-256-CBC 解密密钥
                // 6. 使用解密后的密钥解密数据
                // 7. 返回解密后的 XML 字节流
                //
                // 参考实现：
                // using var aes = Aes.Create();
                // aes.KeySize = 256;
                // aes.Mode = CipherMode.CBC;
                // aes.Padding = PaddingMode.PKCS7;
                // var derive = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256);
                // aes.Key = derive.GetBytes(32);
                // aes.IV = iv;
                // using var decryptor = aes.CreateDecryptor();
                // ...

                _logger?.LogDebug("AES-256-CBC 自行解密尚未实现");
                return null;
            }
            catch (Exception ex)
            {
                _logger?.LogDebug(ex, "AES 解密失败");
                return null;
            }
        }
    }
}
