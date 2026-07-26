namespace WeijingControl.Core.Models.Enums
{
    /// <summary>
    /// MQTT 消息服务质量等级（对应 MQTT 协议 QoS 定义）。
    /// </summary>
    public enum MqttQosLevel
    {
        /// <summary>至多一次（QoS 0）— 火忘模式，不保证送达。</summary>
        AtMostOnce = 0,

        /// <summary>至少一次（QoS 1）— 保证送达，可能重复。</summary>
        AtLeastOnce = 1,

        /// <summary>恰好一次（QoS 2）— 保证送达且不重复。</summary>
        ExactlyOnce = 2
    }
}
