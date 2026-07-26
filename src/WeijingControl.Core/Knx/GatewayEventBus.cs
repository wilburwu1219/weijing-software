using System;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Models.Enums;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// 网关事件总线 — 统一管理网关状态变更和报文事件的订阅/发布。
    /// 解耦事件源（GatewayManager）与事件消费者（TelegramLogger、MqttBridge 等）。
    /// 所有事件在非 UI 线程触发，订阅者需自行处理线程切换。
    /// </summary>
    public class GatewayEventBus
    {
        private readonly ILogger<GatewayEventBus>? _logger;

        /// <summary>构造事件总线</summary>
        /// <param name="logger">日志记录器</param>
        public GatewayEventBus(ILogger<GatewayEventBus>? logger = null)
        {
            _logger = logger;
        }

        /// <summary>网关状态变更事件</summary>
        public event EventHandler<GatewayStateEventArgs>? GatewayStateChanged;

        /// <summary>组地址报文接收事件</summary>
        public event EventHandler<GroupMessageEventArgs>? GroupMessageReceived;

        /// <summary>
        /// 发布网关状态变更事件。
        /// </summary>
        /// <param name="e">事件参数</param>
        public void PublishGatewayStateChanged(GatewayStateEventArgs e)
        {
            try
            {
                GatewayStateChanged?.Invoke(this, e);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "发布网关状态变更事件异常: {GatewayId}", e.GatewayId);
            }
        }

        /// <summary>
        /// 发布组地址报文接收事件。
        /// </summary>
        /// <param name="e">事件参数</param>
        public void PublishGroupMessage(GroupMessageEventArgs e)
        {
            try
            {
                GroupMessageReceived?.Invoke(this, e);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "发布报文事件异常: {GatewayId}", e.GatewayId);
            }
        }
    }
}
