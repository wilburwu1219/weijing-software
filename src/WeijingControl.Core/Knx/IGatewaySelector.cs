using System.Collections.Generic;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// 网关负载均衡选择策略接口。
    /// 根据不同策略从可用网关池中选择一个网关进行报文发送。
    /// </summary>
    public interface IGatewaySelector
    {
        /// <summary>策略名称（如 "RoundRobin"、"LeastLoad"、"Nearest"）</summary>
        string Name { get; }

        /// <summary>
        /// 从可用网关列表中选择一个网关。
        /// </summary>
        /// <param name="gateways">当前可用的网关列表（已过滤为 Connected 状态）</param>
        /// <returns>选中的网关；列表为空时返回 null</returns>
        IKnxGateway? Select(IReadOnlyList<IKnxGateway> gateways);
    }
}
