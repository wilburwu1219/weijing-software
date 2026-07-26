using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Ets
{
    /// <summary>
    /// knxkeys 文件解析器 — 解析 ETS6 加密的 .knxkeys 文件。
    /// .knxkeys 是 XML 加密文件，包含组地址和 KNX 安全密钥信息。
    /// 解密委托给 KnxkeysDecryptor，解密后解析 XML 提取组地址和密钥。
    /// </summary>
    public class KnxkeysParser : IEtsParser
    {
        private readonly KnxkeysDecryptor _decryptor;
        private readonly ILogger<KnxkeysParser>? _logger;

        /// <inheritdoc/>
        public string[] SupportedExtensions => new[] { ".knxkeys" };

        /// <summary>
        /// 构造 knxkeys 解析器。
        /// </summary>
        /// <param name="decryptor">knxkeys 解密器。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public KnxkeysParser(KnxkeysDecryptor decryptor, ILogger<KnxkeysParser>? logger = null)
        {
            _decryptor = decryptor ?? throw new ArgumentNullException(nameof(decryptor));
            _logger = logger;
        }

        /// <inheritdoc/>
        public bool CanParse(string filePath)
        {
            return EtsVersionDetector.IsKnxkeysFile(filePath);
        }

        /// <inheritdoc/>
        public async Task<EtsProjectData> ParseAsync(string filePath)
        {
            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException($"knxkeys 文件不存在: {filePath}", filePath);
            }

            if (!CanParse(filePath))
            {
                throw new InvalidOperationException($"文件不是有效的 .knxkeys 格式: {filePath}");
            }

            // 检查解密支持
            if (!_decryptor.IsSupported())
            {
                var reason = _decryptor.GetUnsupportedReason();
                throw new NotSupportedException(
                    $"不支持 knxkeys 文件解密。{reason}");
            }

            // 提示用户输入密码（通过异常消息传递）
            // 实际使用时密码应由 UI 层提供，此处通过临时机制传递
            // 注意：此方法需要密码参数，但 IEtsParser 接口未包含密码参数
            // 实际调用方应使用 ParseAsync(filePath, password) 重载
            throw new InvalidOperationException(
                "knxkeys 文件需要密码解密，请使用 ParseAsync(filePath, password) 重载方法。");
        }

        /// <summary>
        /// 异步解析 knxkeys 文件（带密码）。
        /// </summary>
        /// <param name="filePath">.knxkeys 文件路径。</param>
        /// <param name="password">ETS 项目密码。</param>
        /// <returns>解析后的 EtsProjectData 对象。</returns>
        public async Task<EtsProjectData> ParseAsync(string filePath, string password)
        {
            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException($"knxkeys 文件不存在: {filePath}", filePath);
            }

            if (!CanParse(filePath))
            {
                throw new InvalidOperationException($"文件不是有效的 .knxkeys 格式: {filePath}");
            }

            if (string.IsNullOrEmpty(password))
            {
                throw new ArgumentException("knxkeys 解密密码不能为空", nameof(password));
            }

            _logger?.LogInformation("开始解密 knxkeys 文件: {Path}", filePath);

            // 解密文件
            var decryptedBytes = _decryptor.Decrypt(filePath, password);
            if (decryptedBytes == null || decryptedBytes.Length == 0)
            {
                throw new InvalidOperationException(
                    "knxkeys 文件解密失败。请检查密码是否正确，或使用明文 .knxproj 文件导入。");
            }

            _logger?.LogInformation("knxkeys 解密成功，开始解析 XML 内容");

            // 解析解密后的 XML
            var result = new EtsProjectData
            {
                ProjectName = Path.GetFileNameWithoutExtension(filePath),
                Version = EtsVersion.ETS6.ToString()
            };

            // 加载解密后的 XML 文档
            XDocument doc;
            using (var ms = new MemoryStream(decryptedBytes))
            {
                doc = await Task.Run(() => XDocument.Load(ms));
            }

            // 解析组地址
            ParseGroupAddressesFromKeyring(doc, result);

            _logger?.LogInformation("knxkeys 解析完成: {GaCount} 个组地址", result.GroupAddresses.Count);

            return result;
        }

        /// <summary>
        /// 从解密后的 knxkeys XML 中解析组地址。
        /// knxkeys 的 XML 结构包含 Keyring → GroupAddresses → GroupAddress 节点。
        /// </summary>
        /// <param name="doc">解密后的 XML 文档。</param>
        /// <param name="result">解析结果。</param>
        private void ParseGroupAddressesFromKeyring(XDocument doc, EtsProjectData result)
        {
            var root = doc.Root;
            if (root == null)
            {
                _logger?.LogWarning("knxkeys XML 根节点为空");
                return;
            }

            // 查找所有 GroupAddress 节点
            var gaElements = doc.Descendants()
                .Where(e => e.Name.LocalName == "GroupAddress");

            foreach (var ga in gaElements)
            {
                var address = GetAttribute(ga, "Address") ?? string.Empty;
                var name = GetAttribute(ga, "Name") ?? string.Empty;
                var dptRaw = GetAttribute(ga, "DatapointType") ?? string.Empty;
                var description = GetAttribute(ga, "Description") ?? string.Empty;

                if (!string.IsNullOrEmpty(address))
                {
                    result.GroupAddresses.Add(new EtsGroupAddress
                    {
                        Address = address,
                        Name = name,
                        DptType = KnxprojParser.ConvertDpstToDpt(dptRaw),
                        Description = description
                    });
                }
            }
        }

        /// <summary>
        /// 安全获取 XML 元素属性值（兼容大小写和命名空间）。
        /// </summary>
        /// <param name="element">XML 元素。</param>
        /// <param name="attrName">属性名。</param>
        /// <returns>属性值；不存在返回 null。</returns>
        private static string? GetAttribute(XElement element, string attrName)
        {
            var attr = element.Attribute(attrName);
            if (attr != null) return attr.Value;

            attr = element.Attributes().FirstOrDefault(a =>
                string.Equals(a.Name.LocalName, attrName, StringComparison.OrdinalIgnoreCase));

            return attr?.Value;
        }
    }
}
