using System;
using System.Threading.Tasks;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Mqtt
{
    /// <summary>
    /// MQTT 消息接收事件参数。
    /// </summary>
    public class MqttMessageReceivedEventArgs : EventArgs
    {
        /// <summary>MQTT 主题</summary>
        public string Topic { get; }

        /// <summary>消息负载（JSON 字符串）</summary>
        public string Payload { get; }

        /// <summary>接收时间（UTC）</summary>
        public DateTime Timestamp { get; } = DateTime.UtcNow;

        /// <summary>
        /// 构造 MQTT 消息接收事件参数。
        /// </summary>
        /// <param name="topic">主题。</param>
        /// <param name="payload">消息负载。</param>
        public MqttMessageReceivedEventArgs(string topic, string payload)
        {
            Topic = topic ?? string.Empty;
            Payload = payload ?? string.Empty;
        }
    }

    /// <summary>
    /// MQTT 桥接接口 — 实现 KNX ↔ MQTT 双向数据桥接。
    /// 上行：KNX 总线报文 → MQTT 状态发布（status/event/sync/heartbeat 主题）。
    /// 下行：MQTT 控制指令 → KNX 总线写入（control 主题）。
    /// </summary>
    public interface IMqttBridge : IDisposable
    {
        /// <summary>MQTT 客户端是否已连接</summary>
        bool IsConnected { get; }

        /// <summary>MQTT 消息接收事件（下行控制指令）</summary>
        event EventHandler<MqttMessageReceivedEventArgs>? OnMessageReceived;

        /// <summary>
        /// 异步启动 MQTT 桥接 — 连接 Broker、订阅控制主题、绑定 KNX 事件。
        /// </summary>
        /// <returns>启动任务。</returns>
        Task StartAsync();

        /// <summary>
        /// 异步停止 MQTT 桥接 — 取消订阅、断开连接。
        /// </summary>
        /// <returns>停止任务。</returns>
        Task StopAsync();

        /// <summary>
        /// 发布设备状态上行消息（KNX → MQTT）。
        /// </summary>
        /// <param name="point">设备点位。</param>
        /// <param name="value">解码后的值。</param>
        /// <param name="rawData">原始报文数据。</param>
        /// <param name="gatewayId">来源网关 ID。</param>
        /// <returns>发布任务。</returns>
        Task PublishStatusAsync(DevicePoint point, string value, byte[] rawData, string gatewayId);

        /// <summary>
        /// 发布网关心跳消息。
        /// </summary>
        /// <param name="gatewayId">网关 ID。</param>
        /// <param name="online">是否在线。</param>
        /// <returns>发布任务。</returns>
        Task PublishHeartbeatAsync(string gatewayId, bool online);
    }
}
