using System.Collections.Generic;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// 轮询负载均衡策略 — 按顺序循环分配网关。
    /// 线程安全的原子索引递增，适合均匀分布负载。
    /// </summary>
    public class RoundRobinSelector : IGatewaySelector
    {
        private int _index = 0;
        private readonly object _lock = new object();

        /// <inheritdoc/>
        public string Name => "RoundRobin";

        /// <inheritdoc/>
        public IKnxGateway? Select(IReadOnlyList<IKnxGateway> gateways)
        {
            if (gateways == null || gateways.Count == 0) return null;

            lock (_lock)
            {
                int idx = _index % gateways.Count;
                _index = (_index + 1) % gateways.Count;
                return gateways[idx];
            }
        }
    }
}
