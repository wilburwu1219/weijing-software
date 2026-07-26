using System;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Mqtt
{
    /// <summary>
    /// MQTT 主题构建器 — 按架构文档 10.1 节规范构建 MQTT 主题。
    /// 主题格式: {prefix}/{location}/{device_type}/{action}
    /// - prefix: MqttConfig.TenantPrefix（默认 "weijing"）
    /// - location: building-a/floor-3/room-301（斜杠分隔层级）
    /// - device_type: light, dimmer, color_temp, rgb, rgbcw, hvac, floor_heating, fresh_air, music, sensor, curtain, meter
    /// - action: status(上行), control(下行), event(上行), sync(上行), heartbeat(上行)
    /// </summary>
    public class MqttTopicBuilder
    {
        private readonly string _topicRoot;

        /// <summary>
        /// 构造主题构建器。
        /// </summary>
        /// <param name="mqttConfig">MQTT 配置（提供租户前缀）。</param>
        public MqttTopicBuilder(MqttConfig mqttConfig)
        {
            _topicRoot = mqttConfig?.GetTopicRoot() ?? "weijing/";
        }

        /// <summary>
        /// 构建状态上行主题。
        /// </summary>
        /// <param name="location">设备位置路径。</param>
        /// <param name="deviceType">设备类型字符串。</param>
        /// <returns>完整主题: {prefix}/{location}/{deviceType}/status</returns>
        public string BuildStatusTopic(string location, string deviceType)
        {
            var loc = SanitizeLocation(location);
            var dt = SanitizeDeviceType(deviceType);
            return $"{_topicRoot}{loc}/{dt}/status";
        }

        /// <summary>
        /// 构建控制下行主题。
        /// </summary>
        /// <param name="location">设备位置路径。</param>
        /// <param name="deviceType">设备类型字符串。</param>
        /// <returns>完整主题: {prefix}/{location}/{deviceType}/control</returns>
        public string BuildControlTopic(string location, string deviceType)
        {
            var loc = SanitizeLocation(location);
            var dt = SanitizeDeviceType(deviceType);
            return $"{_topicRoot}{loc}/{dt}/control";
        }

        /// <summary>
        /// 构建事件上行主题。
        /// </summary>
        /// <param name="location">设备位置路径。</param>
        /// <param name="deviceType">设备类型字符串。</param>
        /// <returns>完整主题: {prefix}/{location}/{deviceType}/event</returns>
        public string BuildEventTopic(string location, string deviceType)
        {
            var loc = SanitizeLocation(location);
            var dt = SanitizeDeviceType(deviceType);
            return $"{_topicRoot}{loc}/{dt}/event";
        }

        /// <summary>
        /// 构建同步上行主题。
        /// </summary>
        /// <param name="location">设备位置路径。</param>
        /// <param name="deviceType">设备类型字符串。</param>
        /// <returns>完整主题: {prefix}/{location}/{deviceType}/sync</returns>
        public string BuildSyncTopic(string location, string deviceType)
        {
            var loc = SanitizeLocation(location);
            var dt = SanitizeDeviceType(deviceType);
            return $"{_topicRoot}{loc}/{dt}/sync";
        }

        /// <summary>
        /// 构建网关心跳主题。
        /// </summary>
        /// <param name="gatewayId">网关 ID。</param>
        /// <returns>完整主题: {prefix}/gateway/{gatewayId}/heartbeat</returns>
        public string BuildHeartbeatTopic(string gatewayId)
        {
            var gid = string.IsNullOrWhiteSpace(gatewayId) ? "unknown" : gatewayId;
            return $"{_topicRoot}gateway/{gid}/heartbeat";
        }

        /// <summary>
        /// 构建控制主题订阅过滤器（订阅所有下行控制指令）。
        /// </summary>
        /// <returns>MQTT 通配符过滤器: {prefix}/+/+/control</returns>
        public string BuildSubscriptionFilter()
        {
            return $"{_topicRoot}+/+/control";
        }

        /// <summary>
        /// 构建全部状态订阅过滤器（订阅所有上行状态）。
        /// </summary>
        /// <returns>MQTT 通配符过滤器: {prefix}/+/+/status</returns>
        public string BuildStatusSubscriptionFilter()
        {
            return $"{_topicRoot}+/+/status";
        }

        /// <summary>
        /// 解析 MQTT 主题，提取位置、设备类型和动作。
        /// 主题格式: {prefix}/{location}/{deviceType}/{action}
        /// 注意：location 可能包含多级斜杠。
        /// </summary>
        /// <param name="topic">完整 MQTT 主题。</param>
        /// <returns>(location, deviceType, action) 元组；解析失败返回空字符串。</returns>
        public (string location, string deviceType, string action) ParseTopic(string topic)
        {
            if (string.IsNullOrWhiteSpace(topic))
            {
                return (string.Empty, string.Empty, string.Empty);
            }

            // 移除前缀
            var withoutPrefix = topic;
            if (topic.StartsWith(_topicRoot, StringComparison.OrdinalIgnoreCase))
            {
                withoutPrefix = topic.Substring(_topicRoot.Length);
            }

            var parts = withoutPrefix.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3)
            {
                return (string.Empty, string.Empty, string.Empty);
            }

            // 最后两段是 deviceType 和 action
            var action = parts[^1];
            var deviceType = parts[^2];
            // 中间所有段组合为 location
            var location = string.Join("/", parts, 0, parts.Length - 2);

            return (location, deviceType, action);
        }

        /// <summary>
        /// 清理位置路径，确保符合 MQTT 主题规范。
        /// 移除首尾斜杠，空路径返回 "default"。
        /// </summary>
        /// <param name="location">原始位置路径。</param>
        /// <returns>清理后的位置路径。</returns>
        private static string SanitizeLocation(string location)
        {
            if (string.IsNullOrWhiteSpace(location))
            {
                return "default";
            }

            return location
                .Trim('/')
                .Replace(' ', '-')
                .Replace('\\', '/');
        }

        /// <summary>
        /// 将设备类型枚举名称转换为 MQTT 主题格式（小写下划线）。
        /// 如 "FloorHeating" → "floor_heating", "ColorTemp" → "color_temp"。
        /// </summary>
        /// <param name="deviceType">设备类型字符串。</param>
        /// <returns>小写下划线格式的设备类型。</returns>
        private static string SanitizeDeviceType(string deviceType)
        {
            if (string.IsNullOrWhiteSpace(deviceType))
            {
                return "unknown";
            }

            // 驼峰转下划线: FloorHeating → floor_heating
            var result = string.Empty;
            foreach (var c in deviceType)
            {
                if (char.IsUpper(c) && result.Length > 0)
                {
                    result += "_";
                }
                result += char.ToLower(c);
            }

            return result;
        }
    }
}
