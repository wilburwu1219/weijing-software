using System.Collections.Generic;
using System.Linq;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// 最低负载负载均衡策略 — 优先选择当前活跃连接数最少的网关。
    /// 适合处理突发大量并发写入场景。
    /// </summary>
    public class LeastLoadSelector : IGatewaySelector
    {
        /// <inheritdoc/>
        public string Name => "LeastLoad";

        /// <inheritdoc/>
        public IKnxGateway? Select(IReadOnlyList<IKnxGateway> gateways)
        {
            if (gateways == null || gateways.Count == 0) return null;

            // 选择活跃连接数最少的网关；相同时取第一个
            return gateways.Aggregate((min, next) =>
                next.ActiveConnectionCount < min.ActiveConnectionCount ? next : min);
        }
    }
}
