using System;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;

namespace WeijingControl.Core.Ets
{
    /// <summary>
    /// ETS 版本枚举 — 标识 ETS 项目文件的来源版本。
    /// </summary>
    public enum EtsVersion
    {
        /// <summary>ETS 4.x — 早期版本，使用 .knxproj 格式，XML 结构较简单。</summary>
        ETS4,

        /// <summary>ETS 5.x — 主流版本，.knxproj 格式完善，支持完整建筑结构。</summary>
        ETS5,

        /// <summary>ETS 6.x — 最新版本，.knxproj 格式扩展，部分项目使用 .knxkeys 加密。</summary>
        ETS6,

        /// <summary>未知版本 — 无法识别的文件格式。</summary>
        Unknown
    }

    /// <summary>
    /// ETS 版本检测器 — 通过文件扩展名和内部 XML 结构判断 ETS 版本。
    /// 用于在解析前选择合适的解析器和提示用户兼容性。
    /// </summary>
    public static class EtsVersionDetector
    {
        /// <summary>
        /// 检测指定文件的 ETS 版本。
        /// 检测策略：优先检查 .knxkeys 扩展名（ETS6），其次解析 .knxproj 内部 XML 的 Schema 版本属性。
        /// </summary>
        /// <param name="filePath">文件绝对路径。</param>
        /// <returns>检测到的 ETS 版本；无法识别返回 Unknown。</returns>
        public static EtsVersion DetectVersion(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return EtsVersion.Unknown;
            }

            var extension = Path.GetExtension(filePath).ToLowerInvariant();

            // .knxkeys 文件是 ETS6 引入的加密格式
            if (extension == ".knxkeys")
            {
                return EtsVersion.ETS6;
            }

            // .knxproj 文件需要检查内部 XML 结构确定版本
            if (extension == ".knxproj")
            {
                return DetectKnxprojVersion(filePath);
            }

            return EtsVersion.Unknown;
        }

        /// <summary>
        /// 验证指定文件是否为有效的 .knxproj 文件。
        /// 检查文件扩展名和 ZIP 内部是否包含 0.xml 项目文件。
        /// </summary>
        /// <param name="filePath">文件路径。</param>
        /// <returns>有效返回 true。</returns>
        public static bool IsKnxprojFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return false;
            }

            if (Path.GetExtension(filePath).ToLowerInvariant() != ".knxproj")
            {
                return false;
            }

            try
            {
                using var zip = ZipFile.OpenRead(filePath);
                // .knxproj 是 ZIP 包，内部包含 0.xml（项目主文件）
                return zip.GetEntry("0.xml") != null;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 验证指定文件是否为 knxkeys 加密文件。
        /// 检查文件扩展名和是否为有效的 XML 文件。
        /// </summary>
        /// <param name="filePath">文件路径。</param>
        /// <returns>有效返回 true。</returns>
        public static bool IsKnxkeysFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return false;
            }

            if (Path.GetExtension(filePath).ToLowerInvariant() != ".knxkeys")
            {
                return false;
            }

            try
            {
                // knxkeys 是 XML 文件，根节点通常为 <Keyring> 或 <SignedKeyring>
                var doc = XDocument.Load(filePath);
                var rootName = doc.Root?.Name.LocalName ?? string.Empty;
                return rootName == "Keyring" || rootName == "SignedKeyring";
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 通过解析 .knxproj 内部 XML 的 Schema 版本属性判断 ETS 版本。
        /// </summary>
        /// <param name="filePath">.knxproj 文件路径。</param>
        /// <returns>ETS 版本。</returns>
        private static EtsVersion DetectKnxprojVersion(string filePath)
        {
            try
            {
                using var zip = ZipFile.OpenRead(filePath);
                var entry = zip.GetEntry("0.xml");
                if (entry == null)
                {
                    return EtsVersion.Unknown;
                }

                using var stream = entry.Open();
                var doc = XDocument.Load(stream);

                // 检查根节点的 xmlns 或 ToolVersion 属性
                var root = doc.Root;
                if (root == null)
                {
                    return EtsVersion.Unknown;
                }

                // ETS6 的 knxproj 包含 xmlns="http://knx.org/xml/project/21"
                // ETS5 的 knxproj 包含 xmlns="http://knx.org/xml/project/20"
                // ETS4 的 knxproj 包含 xmlns="http://knx.org/xml/project/12"
                var xmlns = root.GetDefaultNamespace().NamespaceName;
                if (xmlns.Contains("/21"))
                {
                    return EtsVersion.ETS6;
                }

                if (xmlns.Contains("/20"))
                {
                    return EtsVersion.ETS5;
                }

                if (xmlns.Contains("/12"))
                {
                    return EtsVersion.ETS4;
                }

                // 检查 ToolVersion 属性
                var toolVersion = root.Attribute("ToolVersion")?.Value;
                if (!string.IsNullOrEmpty(toolVersion))
                {
                    if (toolVersion.StartsWith("6"))
                    {
                        return EtsVersion.ETS6;
                    }

                    if (toolVersion.StartsWith("5"))
                    {
                        return EtsVersion.ETS5;
                    }

                    if (toolVersion.StartsWith("4"))
                    {
                        return EtsVersion.ETS4;
                    }
                }

                // 默认按 ETS5 处理（最常见格式）
                return EtsVersion.ETS5;
            }
            catch
            {
                return EtsVersion.Unknown;
            }
        }
    }
}
