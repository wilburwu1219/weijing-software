using System;
using System.Collections.Generic;
using System.Linq;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Ets
{
    /// <summary>
    /// ETS 数据转换器 — 将 ETS 解析结果转换为系统内部 DevicePoint 列表。
    /// 负责组地址 → 设备点位映射、DPT 类型标准化、建筑结构路径提取。
    /// </summary>
    public static class EtsDataConverter
    {
        /// <summary>
        /// 将 ETS 项目数据转换为 DevicePoint 列表。
        /// 每个 ETS 组地址映射为一个 DevicePoint：
        /// - Id = 新 GUID
        /// - ControlAddress / StatusAddress = 组地址
        /// - DptType = 转换后的标准 DPT 格式
        /// - Name = 组地址名称
        /// - LocationPath = 从建筑结构提取的层级路径
        /// </summary>
        /// <param name="etsData">ETS 项目解析数据。</param>
        /// <returns>设备点位列表。</returns>
        public static List<DevicePoint> ConvertToDevicePoints(EtsProjectData etsData)
        {
            if (etsData == null)
            {
                throw new ArgumentNullException(nameof(etsData));
            }

            var points = new List<DevicePoint>();
            var addressToDptMap = BuildAddressToDptMap(etsData);

            // 构建建筑部分 ID → 位置路径映射
            var buildingPartPaths = BuildBuildingPartPaths(etsData);

            foreach (var ga in etsData.GroupAddresses)
            {
                if (string.IsNullOrWhiteSpace(ga.Address))
                {
                    continue;
                }

                var point = new DevicePoint
                {
                    Id = Guid.NewGuid().ToString(),
                    Name = string.IsNullOrWhiteSpace(ga.Name) ? ga.Address : ga.Name,
                    ControlAddress = ga.Address,
                    StatusAddress = ga.Address, // 默认控制地址 = 状态地址
                    DptType = string.IsNullOrWhiteSpace(ga.DptType) ? "DPT 1.001 (Switch)" : ga.DptType,
                    Enabled = true
                };

                // 从建筑结构提取位置路径
                if (!string.IsNullOrEmpty(ga.BuildingPartRef) &&
                    buildingPartPaths.TryGetValue(ga.BuildingPartRef, out var locationPath))
                {
                    point.LocationPath = locationPath;
                }

                // 根据组地址名称推断设备类型
                point.DeviceType = InferDeviceType(ga.Name, ga.DptType);

                points.Add(point);
            }

            return points;
        }

        /// <summary>
        /// 构建组地址 → DPT 类型映射字典。
        /// 用于 KNX 通信层在收到报文时快速查找对应 DPT 类型进行解码。
        /// </summary>
        /// <param name="etsData">ETS 项目解析数据。</param>
        /// <returns>组地址 → DPT 类型字符串映射。</returns>
        public static Dictionary<string, string> BuildAddressToDptMap(EtsProjectData etsData)
        {
            if (etsData == null)
            {
                throw new ArgumentNullException(nameof(etsData));
            }

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var ga in etsData.GroupAddresses)
            {
                if (!string.IsNullOrWhiteSpace(ga.Address))
                {
                    map[ga.Address] = string.IsNullOrWhiteSpace(ga.DptType)
                        ? "DPT 1.001 (Switch)"
                        : ga.DptType;
                }
            }

            return map;
        }

        /// <summary>
        /// 构建建筑部分 ID → 层级位置路径映射。
        /// 递归遍历建筑结构树，为每个节点构建 "Building/Floor/Room" 格式的路径。
        /// </summary>
        /// <param name="etsData">ETS 项目解析数据。</param>
        /// <returns>建筑部分引用 ID → 位置路径映射。</returns>
        private static Dictionary<string, string> BuildBuildingPartPaths(EtsProjectData etsData)
        {
            var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var building in etsData.Buildings)
            {
                TraverseBuildingStructure(building, string.Empty, paths);
            }

            return paths;
        }

        /// <summary>
        /// 递归遍历建筑结构树，构建每个节点的完整路径。
        /// </summary>
        /// <param name="node">当前节点。</param>
        /// <param name="parentPath">父节点路径。</param>
        /// <param name="paths">输出路径字典。</param>
        private static void TraverseBuildingStructure(
            EtsBuildingStructure node,
            string parentPath,
            Dictionary<string, string> paths)
        {
            var currentPath = string.IsNullOrEmpty(parentPath)
                ? SanitizeLocationSegment(node.Name)
                : $"{parentPath}/{SanitizeLocationSegment(node.Name)}";

            // 用节点名称作为引用 ID 的替代（ETS knxproj 中 BuildingPart 使用 Id 属性引用）
            if (!string.IsNullOrEmpty(node.Name))
            {
                paths[node.Name] = currentPath;
            }

            // 递归处理子节点
            foreach (var child in node.Children)
            {
                TraverseBuildingStructure(child, currentPath, paths);
            }
        }

        /// <summary>
        /// 清理位置路径段中的特殊字符，确保符合 MQTT 主题规范。
        /// 移除斜杠、空格替换为连字符。
        /// </summary>
        /// <param name="segment">原始路径段。</param>
        /// <returns>清理后的路径段。</returns>
        private static string SanitizeLocationSegment(string segment)
        {
            if (string.IsNullOrWhiteSpace(segment))
            {
                return "unknown";
            }

            return segment
                .Replace('/', '-')
                .Replace(' ', '-')
                .Replace('\\', '-')
                .Trim();
        }

        /// <summary>
        /// 根据组地址名称和 DPT 类型推断设备类型。
        /// 使用名称关键词匹配 + DPT 类型映射双重判断。
        /// </summary>
        /// <param name="gaName">组地址名称。</param>
        /// <param name="dptType">DPT 类型字符串。</param>
        /// <returns>推断的设备类型。</returns>
        private static DeviceType InferDeviceType(string gaName, string dptType)
        {
            var nameLower = (gaName ?? string.Empty).ToLowerInvariant();
            var dptLower = (dptType ?? string.Empty).ToLowerInvariant();

            // 名称关键词匹配（优先级高）
            if (nameLower.Contains("light") || nameLower.Contains("灯") || nameLower.Contains("switch") || nameLower.Contains("开关"))
            {
                if (nameLower.Contains("dim") || nameLower.Contains("调光"))
                {
                    return DeviceType.Dimmer;
                }

                if (nameLower.Contains("color") || nameLower.Contains("rgb") || nameLower.Contains("色彩"))
                {
                    return DeviceType.Rgb;
                }

                if (nameLower.Contains("temp") || nameLower.Contains("色温"))
                {
                    return DeviceType.ColorTemp;
                }

                return DeviceType.Light;
            }

            if (nameLower.Contains("hvac") || nameLower.Contains("空调") || nameLower.Contains("climate"))
            {
                return DeviceType.Hvac;
            }

            if (nameLower.Contains("heating") || nameLower.Contains("地暖"))
            {
                return DeviceType.FloorHeating;
            }

            if (nameLower.Contains("fresh air") || nameLower.Contains("新风"))
            {
                return DeviceType.FreshAir;
            }

            if (nameLower.Contains("music") || nameLower.Contains("音乐") || nameLower.Contains("audio"))
            {
                return DeviceType.Music;
            }

            if (nameLower.Contains("curtain") || nameLower.Contains("窗帘") || nameLower.Contains("blind") || nameLower.Contains("shutter"))
            {
                return DeviceType.Curtain;
            }

            if (nameLower.Contains("meter") || nameLower.Contains("电表") || nameLower.Contains("energy"))
            {
                return DeviceType.Meter;
            }

            // 风机盘管温控（独立类型，原并入 Hvac）
            if (nameLower.Contains("风机盘管") || nameLower.Contains("fan coil") || nameLower.Contains("fancoil"))
            {
                return DeviceType.FanCoil;
            }

            // 人体存在传感器（独立类型，原并入 Sensor）
            if (nameLower.Contains("人体存在") || nameLower.Contains("存在传感器") ||
                nameLower.Contains("presence") || nameLower.Contains("occupancy"))
            {
                return DeviceType.Presence;
            }

            // 五合一空气质量复合传感器（独立类型，原并入 Sensor）
            if (nameLower.Contains("空气质量") || nameLower.Contains("五合一") ||
                nameLower.Contains("air quality") || nameLower.Contains("airquality"))
            {
                return DeviceType.AirQuality;
            }

            if (nameLower.Contains("sensor") || nameLower.Contains("传感") || nameLower.Contains("温度") || nameLower.Contains("湿度"))
            {
                return DeviceType.Sensor;
            }

            // DPT 类型推断（降级）
            // KNX DPT 1.018 — Occupancy / Presence：人体存在传感器
            if (dptLower.Contains("1.018"))
            {
                return DeviceType.Presence;
            }

            if (dptLower.Contains("232."))
            {
                return DeviceType.Rgb;
            }

            if (dptLower.Contains("242."))
            {
                return DeviceType.Rgbcw;
            }

            if (dptLower.Contains("20.102") || dptLower.Contains("hvac"))
            {
                return DeviceType.Hvac;
            }

            if (dptLower.Contains("5.") && !dptLower.Contains("50."))
            {
                return DeviceType.Dimmer;
            }

            if (dptLower.Contains("9."))
            {
                return DeviceType.Sensor;
            }

            // 默认类型
            return DeviceType.Light;
        }
    }
}
