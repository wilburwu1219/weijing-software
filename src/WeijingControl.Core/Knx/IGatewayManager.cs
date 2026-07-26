using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// 多网关管理器接口 — 统一管理 ≤254 个 KNX IP 网关的注册、连接、读写和负载均衡。
    /// 高层 API，内部使用 IDptProcessor 编解码、IGatewaySelector 选择网关、
    /// GatewayHealthMonitor 监控健康状态。
    /// </summary>
    public interface IGatewayManager : IDisposable
    {
        /// <summary>
        /// 注册网关到管理器。
        /// </summary>
        /// <param name="config">网关配置</param>
        void RegisterGateway(GatewayConfig config);

        /// <summary>
        /// 从管理器中移除网关（会自动断开连接）。
        /// </summary>
        /// <param name="gatewayId">网关 ID</param>
        void UnregisterGateway(string gatewayId);

        /// <summary>
        /// 异步连接所有已注册且启用的网关。
        /// </summary>
        Task ConnectAllAsync();

        /// <summary>
        /// 异步断开所有网关连接。
        /// </summary>
        Task DisconnectAllAsync();

        /// <summary>
        /// 获取指定网关实例。
        /// </summary>
        /// <param name="gatewayId">网关 ID</param>
        /// <returns>网关实例；不存在返回 null</returns>
        IKnxGateway? GetGateway(string gatewayId);

        /// <summary>
        /// 获取所有已注册网关列表。
        /// </summary>
        IReadOnlyList<IKnxGateway> GetAllGateways();

        /// <summary>
        /// 选择一个可用网关（按负载均衡策略）。
        /// </summary>
        /// <param name="deviceLocation">设备位置路径（用于就近选择，可空）</param>
        /// <returns>选中的网关；无可用网关返回 null</returns>
        IKnxGateway? SelectGateway(string? deviceLocation = null);

        /// <summary>
        /// 异步写入组地址值（自动选择网关 + 编码）。
        /// </summary>
        /// <param name="groupAddress">组地址（如 "1/1/1"）</param>
        /// <param name="data">已编码的报文数据</param>
        /// <returns>写入是否成功</returns>
        Task<bool> WriteGroupValueAsync(string groupAddress, byte[] data);

        /// <summary>
        /// 异步读取组地址值（发送 Read 请求并等待 Response）。
        /// </summary>
        /// <param name="groupAddress">组地址</param>
        /// <returns>读取到的数据；失败返回 null</returns>
        Task<byte[]?> ReadGroupValueAsync(string groupAddress);

        /// <summary>
        /// 异步发送 Read 请求（不等待响应）。
        /// </summary>
        /// <param name="groupAddress">组地址</param>
        /// <returns>请求是否发送成功</returns>
        Task<bool> RequestGroupValueAsync(string groupAddress);

        /// <summary>
        /// 获取已连接网关数量。
        /// </summary>
        int ConnectedCount { get; }

        /// <summary>
        /// 获取总注册网关数量。
        /// </summary>
        int TotalCount { get; }

        /// <summary>网关状态变更事件</summary>
        event EventHandler<GatewayStateEventArgs> OnGatewayStateChanged;

        /// <summary>组地址报文接收事件</summary>
        event EventHandler<GroupMessageEventArgs> OnGroupMessageReceived;
    }
}
