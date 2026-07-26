using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Mqtt
{
    /// <summary>
    /// MQTT 订阅管理器 — 管理设备点位与 MQTT 主题的双向映射。
    /// 上行：根据设备点位的 LocationPath + DeviceType 构建状态主题。
    /// 下行：从收到的 MQTT 控制主题反向查找对应的组地址。
    /// 线程安全，使用 ConcurrentDictionary 管理映射。
    /// </summary>
    public class MqttSubscriptionManager
    {
        private readonly MqttTopicBuilder _topicBuilder;
        private readonly ILogger<MqttSubscriptionManager>? _logger;

        /// <summary>组地址 → 设备点位映射（快速查找）</summary>
        private readonly ConcurrentDictionary<string, DevicePoint> _pointByGa = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>设备点位 ID → 状态主题映射</summary>
        private readonly ConcurrentDictionary<string, string> _statusTopicByPointId = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>控制主题 → 组地址映射（下行控制指令查找）</summary>
        private readonly ConcurrentDictionary<string, string> _gaByControlTopic = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// 构造订阅管理器。
        /// </summary>
        /// <param name="topicBuilder">主题构建器。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public MqttSubscriptionManager(MqttTopicBuilder topicBuilder, ILogger<MqttSubscriptionManager>? logger = null)
        {
            _topicBuilder = topicBuilder ?? throw new ArgumentNullException(nameof(topicBuilder));
            _logger = logger;
        }

        /// <summary>
        /// 注册设备点位 — 构建状态/控制主题映射。
        /// 根据 DevicePoint 的 LocationPath 和 DeviceType 构建 MQTT 主题。
        /// </summary>
        /// <param name="point">设备点位。</param>
        public void RegisterDevicePoint(DevicePoint point)
        {
            if (point == null) throw new ArgumentNullException(nameof(point));

            var location = point.LocationPath ?? string.Empty;
            var deviceTypeStr = point.DeviceType.ToString();

            // 构建状态和控制主题
            var statusTopic = _topicBuilder.BuildStatusTopic(location, deviceTypeStr);
            var controlTopic = _topicBuilder.BuildControlTopic(location, deviceTypeStr);

            // 以组地址（状态地址优先，其次控制地址）为键
            var ga = !string.IsNullOrEmpty(point.StatusAddress)
                ? point.StatusAddress
                : point.ControlAddress;

            if (!string.IsNullOrEmpty(ga))
            {
                _pointByGa[ga] = point;
            }

            _statusTopicByPointId[point.Id] = statusTopic;
            _gaByControlTopic[controlTopic] = ga;

            _logger?.LogDebug("注册设备点位: Name={Name}, GA={Ga}, StatusTopic={Status}, ControlTopic={Control}",
                point.Name, ga, statusTopic, controlTopic);
        }

        /// <summary>
        /// 批量注册设备点位。
        /// </summary>
        /// <param name="points">设备点位列表。</param>
        public void RegisterDevicePoints(IEnumerable<DevicePoint> points)
        {
            if (points == null) return;

            foreach (var point in points)
            {
                RegisterDevicePoint(point);
            }
        }

        /// <summary>
        /// 注销设备点位。
        /// </summary>
        /// <param name="pointId">设备点位 ID。</param>
        public void UnregisterDevicePoint(string pointId)
        {
            if (string.IsNullOrEmpty(pointId)) return;

            // 移除状态主题映射
            _statusTopicByPointId.TryRemove(pointId, out _);

            // 查找并移除组地址映射
            var gaToRemove = string.Empty;
            foreach (var kvp in _pointByGa)
            {
                if (kvp.Value.Id == pointId)
                {
                    gaToRemove = kvp.Key;
                    break;
                }
            }

            if (!string.IsNullOrEmpty(gaToRemove))
            {
                _pointByGa.TryRemove(gaToRemove, out _);
            }

            // 移除控制主题映射
            var controlTopicToRemove = string.Empty;
            foreach (var kvp in _gaByControlTopic)
            {
                if (kvp.Value == gaToRemove)
                {
                    controlTopicToRemove = kvp.Key;
                    break;
                }
            }

            if (!string.IsNullOrEmpty(controlTopicToRemove))
            {
                _gaByControlTopic.TryRemove(controlTopicToRemove, out _);
            }

            _logger?.LogDebug("注销设备点位: PointId={PointId}", pointId);
        }

        /// <summary>
        /// 从 MQTT 控制主题反向查找组地址。
        /// </summary>
        /// <param name="topic">MQTT 控制主题。</param>
        /// <returns>对应的组地址；未找到返回 null。</returns>
        public string? GetGroupAddressFromTopic(string topic)
        {
            if (string.IsNullOrEmpty(topic)) return null;

            // 精确匹配
            if (_gaByControlTopic.TryGetValue(topic, out var ga))
            {
                return ga;
            }

            // 尝试通配符匹配（location 可能有多级路径，topic 可能不完全匹配）
            // 遍历查找以相同 deviceType 和 action 结尾的映射
            var (topicLocation, topicDeviceType, topicAction) = _topicBuilder.ParseTopic(topic);
            if (topicAction != "control") return null;

            foreach (var kvp in _gaByControlTopic)
            {
                var (mappedLocation, mappedDeviceType, mappedAction) = _topicBuilder.ParseTopic(kvp.Key);
                if (mappedAction == "control" &&
                    mappedDeviceType == topicDeviceType &&
                    mappedLocation == topicLocation)
                {
                    return kvp.Value;
                }
            }

            return null;
        }

        /// <summary>
        /// 根据组地址查找设备点位。
        /// </summary>
        /// <param name="groupAddress">组地址。</param>
        /// <returns>设备点位；未找到返回 null。</returns>
        public DevicePoint? GetDevicePointByGa(string groupAddress)
        {
            if (string.IsNullOrEmpty(groupAddress)) return null;

            _pointByGa.TryGetValue(groupAddress, out var point);
            return point;
        }

        /// <summary>
        /// 根据设备点位 ID 获取状态主题。
        /// </summary>
        /// <param name="pointId">设备点位 ID。</param>
        /// <returns>状态主题；未找到返回 null。</returns>
        public string? GetStatusTopic(string pointId)
        {
            if (string.IsNullOrEmpty(pointId)) return null;

            _statusTopicByPointId.TryGetValue(pointId, out var topic);
            return topic;
        }

        /// <summary>
        /// 获取所有主题 → 组地址映射。
        /// </summary>
        /// <returns>主题 → 组地址字典。</returns>
        public Dictionary<string, string> GetTopicToGaMap()
        {
            return new Dictionary<string, string>(_gaByControlTopic, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 清除所有映射。
        /// </summary>
        public void Clear()
        {
            _pointByGa.Clear();
            _statusTopicByPointId.Clear();
            _gaByControlTopic.Clear();

            _logger?.LogDebug("订阅管理器已清空");
        }

        /// <summary>
        /// 获取已注册的设备点位数量。
        /// </summary>
        public int RegisteredCount => _pointByGa.Count;
    }
}
