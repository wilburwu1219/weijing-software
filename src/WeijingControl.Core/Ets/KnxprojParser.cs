using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Ets
{
    /// <summary>
    /// .knxproj 文件解析器 — 解析 ETS 导出的项目文件。
    /// .knxproj 是 ZIP 压缩包，内部包含 0.xml（项目主文件），
    /// 使用 System.Xml.Linq 解析组地址、DPT 类型、建筑结构和设备实例。
    /// </summary>
    public class KnxprojParser : IEtsParser
    {
        private readonly ILogger<KnxprojParser>? _logger;

        /// <summary>
        /// DPST 代码到 DPT 描述的映射表。
        /// DPST-{major}-{minor} → "DPT {major}.{minor:000} ({description})"
        /// </summary>
        private static readonly Dictionary<string, string> DpstDescriptions = new()
        {
            { "1.001", "Switch" },
            { "1.002", "Bool" },
            { "1.003", "Enable" },
            { "1.005", "Rocker Action" },
            { "1.006", "Dim" },
            { "1.007", "Move" },
            { "1.010", "Start" },
            { "1.011", "Stop" },
            { "2.001", "Switch Control" },
            { "3.007", "Dimming Control" },
            { "3.008", "Blinds Control" },
            { "5.001", "Percentage" },
            { "5.003", "Angle" },
            { "5.010", "Count" },
            { "6.001", "Percent Scaling" },
            { "6.010", "Value 1 Byte Count" },
            { "7.001", "Value 2 Byte Count" },
            { "9.001", "Temperature" },
            { "9.002", "Humidity" },
            { "9.004", "Light" },
            { "9.005", "Presence" },
            { "9.007", "Humidity" },
            { "9.008", "Air Quality" },
            { "10.001", "Time of Day" },
            { "11.001", "Date" },
            { "12.001", "Value 4 Byte Count" },
            { "13.001", "Counter" },
            { "14.000", "Value 4 Byte" },
            { "16.000", "ASCII String" },
            { "16.001", "String" },
            { "17.001", "Scene Number" },
            { "18.001", "Scene Control" },
            { "19.001", "Date Time" },
            { "20.102", "HVAC Mode" },
            { "21.001", "General Status" },
            { "22.101", "DHW Mode" },
            { "23.102", "Active Energy" },
            { "232.600", "RGB Color" },
            { "242.600", "RGBW Color" }
        };

        /// <inheritdoc/>
        public string[] SupportedExtensions => new[] { ".knxproj" };

        /// <summary>
        /// 构造 .knxproj 解析器。
        /// </summary>
        /// <param name="logger">日志记录器（可空）。</param>
        public KnxprojParser(ILogger<KnxprojParser>? logger = null)
        {
            _logger = logger;
        }

        /// <inheritdoc/>
        public bool CanParse(string filePath)
        {
            return EtsVersionDetector.IsKnxprojFile(filePath);
        }

        /// <inheritdoc/>
        public async Task<EtsProjectData> ParseAsync(string filePath)
        {
            if (!File.Exists(filePath))
            {
                throw new FileNotFoundException($"ETS 项目文件不存在: {filePath}", filePath);
            }

            if (!CanParse(filePath))
            {
                throw new InvalidOperationException($"文件不是有效的 .knxproj 格式: {filePath}");
            }

            _logger?.LogInformation("开始解析 .knxproj 文件: {Path}", filePath);

            var version = EtsVersionDetector.DetectVersion(filePath);
            _logger?.LogInformation("检测到 ETS 版本: {Version}", version);

            // 解压 ZIP 并读取 0.xml
            using var zip = ZipFile.OpenRead(filePath);
            var xmlEntry = zip.GetEntry("0.xml")
                ?? throw new InvalidOperationException(".knxproj 文件中未找到 0.xml 项目主文件");

            XDocument doc;
            using (var stream = xmlEntry.Open())
            {
                doc = await Task.Run(() => XDocument.Load(stream));
            }

            var result = new EtsProjectData
            {
                Version = version.ToString()
            };

            // 解析项目名称
            ParseProjectInfo(doc, result);

            // 解析组地址
            ParseGroupAddresses(doc, result);

            // 解析建筑结构
            ParseBuildingStructure(doc, result);

            _logger?.LogInformation("解析完成: {GaCount} 个组地址, {BuildingCount} 个建筑节点",
                result.GroupAddresses.Count, result.Buildings.Count);

            return result;
        }

        /// <summary>
        /// 解析项目基本信息（名称、版本）。
        /// </summary>
        /// <param name="doc">XML 文档。</param>
        /// <param name="result">解析结果。</param>
        private void ParseProjectInfo(XDocument doc, EtsProjectData result)
        {
            var root = doc.Root;
            if (root == null) return;

            // 项目名称通常在 Project 元素的 Name 属性
            var projectElement = root.Descendants().FirstOrDefault(e =>
                e.Name.LocalName == "Project" || e.Name.LocalName == "KNXProject");

            if (projectElement != null)
            {
                result.ProjectName = projectElement.Attribute("Name")?.Value
                    ?? projectElement.Attribute("name")?.Value
                    ?? Path.GetFileNameWithoutExtension(result.ProjectName);
            }

            if (string.IsNullOrEmpty(result.ProjectName))
            {
                result.ProjectName = "未命名 ETS 项目";
            }
        }

        /// <summary>
        /// 解析组地址列表。
        /// KNX 组地址在 XML 中以 GroupAddress 元素表示，含 Address、Name、DatapointType 属性。
        /// </summary>
        /// <param name="doc">XML 文档。</param>
        /// <param name="result">解析结果。</param>
        private void ParseGroupAddresses(XDocument doc, EtsProjectData result)
        {
            // 查找所有 GroupAddress 元素（兼容不同命名空间）
            var gaElements = doc.Descendants()
                .Where(e => e.Name.LocalName == "GroupAddress")
                .ToList();

            foreach (var ga in gaElements)
            {
                var address = GetAttribute(ga, "Address") ?? string.Empty;
                var name = GetAttribute(ga, "Name") ?? string.Empty;
                var dpstRaw = GetAttribute(ga, "DatapointType") ?? GetAttribute(ga, "DPTs") ?? string.Empty;
                var description = GetAttribute(ga, "Description") ?? string.Empty;
                var buildingPartRef = GetAttribute(ga, "BuildingPart") ?? GetAttribute(ga, "BuildingPartRef") ?? string.Empty;

                // 转换 DPT 格式: DPST-1-1 → 1.001 (Switch)
                var dptType = ConvertDpstToDpt(dpstRaw);

                if (!string.IsNullOrEmpty(address))
                {
                    result.GroupAddresses.Add(new EtsGroupAddress
                    {
                        Address = address,
                        Name = name,
                        DptType = dptType,
                        Description = description,
                        BuildingPartRef = buildingPartRef
                    });
                }
            }

            _logger?.LogDebug("解析到 {Count} 个组地址", result.GroupAddresses.Count);
        }

        /// <summary>
        /// 解析建筑结构（楼栋 → 楼层 → 房间）。
        /// 在 ETS knxproj 中，建筑结构位于 Locations 节点下。
        /// </summary>
        /// <param name="doc">XML 文档。</param>
        /// <param name="result">解析结果。</param>
        private void ParseBuildingStructure(XDocument doc, EtsProjectData result)
        {
            // 查找 Locations 根节点
            var locationsRoot = doc.Descendants()
                .FirstOrDefault(e => e.Name.LocalName == "Locations");

            if (locationsRoot == null)
            {
                _logger?.LogDebug("未找到 Locations 节点，跳过建筑结构解析");
                return;
            }

            // 递归解析建筑结构
            foreach (var child in locationsRoot.Elements())
            {
                var structure = ParseBuildingNode(child);
                if (structure != null)
                {
                    result.Buildings.Add(structure);
                }
            }
        }

        /// <summary>
        /// 递归解析建筑结构节点。
        /// </summary>
        /// <param name="element">XML 元素。</param>
        /// <returns>建筑结构节点；无效返回 null。</returns>
        private EtsBuildingStructure? ParseBuildingNode(XElement element)
        {
            var localName = element.Name.LocalName;
            string nodeType = localName switch
            {
                "Building" => "Building",
                "BuildingPart" => "BuildingPart",
                "Floor" => "Floor",
                "Room" => "Room",
                "Device" => "Device",
                _ => localName
            };

            var name = GetAttribute(element, "Name") ?? GetAttribute(element, "name") ?? nodeType;

            var structure = new EtsBuildingStructure
            {
                Name = name,
                Type = nodeType
            };

            // 递归解析子节点
            foreach (var child in element.Elements())
            {
                var childStructure = ParseBuildingNode(child);
                if (childStructure != null)
                {
                    structure.Children.Add(childStructure);
                }
            }

            return structure;
        }

        /// <summary>
        /// 将 DPST 格式转换为标准 DPT 格式。
        /// DPST-1-1 → "DPT 1.001 (Switch)"
        /// DPST-5-1 → "DPT 5.001 (Percentage)"
        /// 如果无法识别则返回原始值。
        /// </summary>
        /// <param name="dpstRaw">原始 DPST 字符串。</param>
        /// <returns>标准 DPT 格式字符串。</returns>
        public static string ConvertDpstToDpt(string dpstRaw)
        {
            if (string.IsNullOrWhiteSpace(dpstRaw))
            {
                return string.Empty;
            }

            // DPST 格式: "DPST-1-1" 或 "DPST-1-1:1"（带子类型）
            var cleaned = dpstRaw.Trim();
            if (cleaned.StartsWith("DPST-", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = cleaned.Substring(5);
            }

            // 分割 major-minor
            var parts = cleaned.Split(new[] { '-', ':' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 &&
                int.TryParse(parts[0], out int major) &&
                int.TryParse(parts[1], out int minor))
            {
                var dptCode = $"{major}.{minor:D3}";
                var description = DpstDescriptions.TryGetValue(dptCode, out var desc) ? desc : string.Empty;

                return string.IsNullOrEmpty(description)
                    ? $"DPT {dptCode}"
                    : $"DPT {dptCode} ({description})";
            }

            // 可能已经是 DPT 格式
            return dpstRaw;
        }

        /// <summary>
        /// 安全获取 XML 元素属性值（兼容大小写和命名空间）。
        /// </summary>
        /// <param name="element">XML 元素。</param>
        /// <param name="attrName">属性名。</param>
        /// <returns>属性值；不存在返回 null。</returns>
        private static string? GetAttribute(XElement element, string attrName)
        {
            // 优先精确匹配
            var attr = element.Attribute(attrName);
            if (attr != null) return attr.Value;

            // 大小写不敏感匹配
            attr = element.Attributes().FirstOrDefault(a =>
                string.Equals(a.Name.LocalName, attrName, StringComparison.OrdinalIgnoreCase));

            return attr?.Value;
        }
    }
}
