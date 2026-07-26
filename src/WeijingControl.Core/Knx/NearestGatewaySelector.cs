using System;
using System.Collections.Generic;
using System.Linq;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// 最近优先负载均衡策略 — 选择最近一次成功通信的网关。
    /// 维护最后成功时间戳，优先复用刚通信成功的网关以减少延迟。
    /// </summary>
    public class NearestGatewaySelector : IGatewaySelector
    {
        private string? _lastUsedGatewayId;
        private readonly object _lock = new object();

        /// <inheritdoc/>
        public string Name => "Nearest";

        /// <inheritdoc/>
        public IKnxGateway? Select(IReadOnlyList<IKnxGateway> gateways)
        {
            if (gateways == null || gateways.Count == 0) return null;

            lock (_lock)
            {
                // 优先返回上次使用的网关（如果仍可用）
                if (_lastUsedGatewayId != null)
                {
                    var lastUsed = gateways.FirstOrDefault(g => g.Id == _lastUsedGatewayId);
                    if (lastUsed != null)
                        return lastUsed;
                }

                // 降级：返回最后心跳时间最近的网关
                var selected = gateways.OrderByDescending(g => g.LastHeartbeat).FirstOrDefault();
                if (selected != null)
                    _lastUsedGatewayId = selected.Id;
                return selected;
            }
        }

        /// <summary>
        /// 记录成功通信的网关 ID（由 GatewayManager 在写入成功后调用）。
        /// </summary>
        /// <param name="gatewayId">网关 ID</param>
        public void RecordSuccess(string gatewayId)
        {
            lock (_lock)
            {
                _lastUsedGatewayId = gatewayId;
            }
        }
    }
}
