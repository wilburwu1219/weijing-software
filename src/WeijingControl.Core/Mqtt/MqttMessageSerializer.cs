using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Mqtt
{
    /// <summary>
    /// MQTT 控制指令消息 — 从下行 control 主题反序列化。
    /// </summary>
    public class MqttControlMessage
    {
        /// <summary>目标组地址（如 "1/1/1"）</summary>
        [JsonProperty("group_address")]
        public string GroupAddress { get; set; } = string.Empty;

        /// <summary>控制值（字符串格式，如 "On (1)" 或 "50%"）</summary>
        [JsonProperty("value")]
        public string Value { get; set; } = string.Empty;

        /// <summary>DPT 类型（如 "DPT 1.001 (Switch)"）</summary>
        [JsonProperty("dpt_type")]
        public string DptType { get; set; } = string.Empty;

        /// <summary>消息时间戳（ISO 8601）</summary>
        [JsonProperty("timestamp")]
        public string Timestamp { get; set; } = string.Empty;

        /// <summary>来源客户端 ID（可空）</summary>
        [JsonProperty("client_id")]
        public string? ClientId { get; set; }
    }

    /// <summary>
    /// MQTT 状态消息 — 上行 status 主题的 JSON payload。
    /// </summary>
    public class MqttStatusMessage
    {
        /// <summary>解码后的值</summary>
        [JsonProperty("value")]
        public string Value { get; set; } = string.Empty;

        /// <summary>原始报文 HEX 字符串</summary>
        [JsonProperty("raw_value")]
        public string RawValue { get; set; } = string.Empty;

        /// <summary>DPT 类型</summary>
        [JsonProperty("dpt_type")]
        public string DptType { get; set; } = string.Empty;

        /// <summary>组地址</summary>
        [JsonProperty("group_address")]
        public string GroupAddress { get; set; } = string.Empty;

        /// <summary>消息时间戳（ISO 8601）</summary>
        [JsonProperty("timestamp")]
        public string Timestamp { get; set; } = string.Empty;

        /// <summary>设备是否在线</summary>
        [JsonProperty("online")]
        public bool Online { get; set; } = true;

        /// <summary>来源网关 ID</summary>
        [JsonProperty("gateway_id")]
        public string GatewayId { get; set; } = string.Empty;
    }

    /// <summary>
    /// MQTT 心跳消息 — 上行 heartbeat 主题的 JSON payload。
    /// </summary>
    public class MqttHeartbeatMessage
    {
        /// <summary>网关是否在线</summary>
        [JsonProperty("online")]
        public bool Online { get; set; }

        /// <summary>已连接网关数量</summary>
        [JsonProperty("connected_count")]
        public int ConnectedCount { get; set; }

        /// <summary>总注册网关数量</summary>
        [JsonProperty("total_count")]
        public int TotalCount { get; set; }

        /// <summary>消息时间戳（ISO 8601）</summary>
        [JsonProperty("timestamp")]
        public string Timestamp { get; set; } = string.Empty;

        /// <summary>网关 ID</summary>
        [JsonProperty("gateway_id")]
        public string GatewayId { get; set; } = string.Empty;
    }

    /// <summary>
    /// MQTT 消息序列化/反序列化器 — 处理状态上行和控制下行的 JSON payload。
    /// 使用 Newtonsoft.Json 进行序列化。
    /// </summary>
    public class MqttMessageSerializer
    {
        private static readonly JsonSerializerSettings JsonSettings = new()
        {
            NullValueHandling = NullValueHandling.Ignore,
            DateFormatHandling = DateFormatHandling.IsoDateFormat
        };

        /// <summary>
        /// 序列化状态上行消息。
        /// </summary>
        /// <param name="point">设备点位。</param>
        /// <param name="value">解码后的值。</param>
        /// <param name="rawData">原始报文数据。</param>
        /// <param name="gatewayId">来源网关 ID。</param>
        /// <returns>JSON 字符串 payload。</returns>
        public string SerializeStatus(DevicePoint point, string value, byte[] rawData, string gatewayId)
        {
            var message = new MqttStatusMessage
            {
                Value = value ?? string.Empty,
                RawValue = rawData != null
                    ? BitConverter.ToString(rawData).Replace("-", "").ToLowerInvariant()
                    : string.Empty,
                DptType = point?.DptType ?? string.Empty,
                GroupAddress = point?.StatusAddress ?? point?.ControlAddress ?? string.Empty,
                Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                Online = true,
                GatewayId = gatewayId ?? string.Empty
            };

            return JsonConvert.SerializeObject(message, Formatting.None, JsonSettings);
        }

        /// <summary>
        /// 序列化心跳消息。
        /// </summary>
        /// <param name="gatewayId">网关 ID。</param>
        /// <param name="online">是否在线。</param>
        /// <param name="connectedCount">已连接数。</param>
        /// <param name="totalCount">总数。</param>
        /// <returns>JSON 字符串 payload。</returns>
        public string SerializeHeartbeat(string gatewayId, bool online, int connectedCount = 0, int totalCount = 0)
        {
            var message = new MqttHeartbeatMessage
            {
                Online = online,
                ConnectedCount = connectedCount,
                TotalCount = totalCount,
                Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                GatewayId = gatewayId ?? string.Empty
            };

            return JsonConvert.SerializeObject(message, Formatting.None, JsonSettings);
        }

        /// <summary>
        /// 反序列化控制指令消息。
        /// </summary>
        /// <param name="payload">JSON 字符串 payload。</param>
        /// <returns>控制指令对象；解析失败返回 null。</returns>
        public MqttControlMessage? DeserializeControl(string payload)
        {
            if (string.IsNullOrWhiteSpace(payload))
            {
                return null;
            }

            try
            {
                return JsonConvert.DeserializeObject<MqttControlMessage>(payload, JsonSettings);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// 反序列化状态消息。
        /// </summary>
        /// <param name="payload">JSON 字符串 payload。</param>
        /// <returns>状态消息对象；解析失败返回 null。</returns>
        public MqttStatusMessage? DeserializeStatus(string payload)
        {
            if (string.IsNullOrWhiteSpace(payload))
            {
                return null;
            }

            try
            {
                return JsonConvert.DeserializeObject<MqttStatusMessage>(payload, JsonSettings);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
