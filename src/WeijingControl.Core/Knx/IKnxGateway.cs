using System;
using System.Threading.Tasks;
using WeijingControl.Core.Models;
using WeijingControl.Core.Models.Enums;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// 单网关抽象接口 — 封装一个 KNX IP 网关的连接、读写和事件转发。
    /// 实现类（如 KnxIpGateway）内部使用 Falcon SDK KnxBus，
    /// 但接口层使用 string/byte[] 以实现与 SDK 解耦。
    /// </summary>
    public interface IKnxGateway : IDisposable
    {
        /// <summary>网关唯一标识（GUID）</summary>
        string Id { get; }

        /// <summary>网关显示名称</summary>
        string Name { get; }

        /// <summary>当前运行时状态</summary>
        GatewayStatus Status { get; }

        /// <summary>网关配置</summary>
        GatewayConfig Config { get; }

        /// <summary>当前活跃连接数（用于负载均衡统计）</summary>
        int ActiveConnectionCount { get; }

        /// <summary>最后心跳时间（UTC）</summary>
        DateTime LastHeartbeat { get; }

        /// <summary>
        /// 异步连接网关。
        /// </summary>
        /// <returns>连接是否成功</returns>
        Task<bool> ConnectAsync();

        /// <summary>
        /// 异步断开网关连接。
        /// </summary>
        Task DisconnectAsync();

        /// <summary>
        /// 异步写入组地址值。
        /// </summary>
        /// <param name="groupAddress">组地址（如 "1/1/1"）</param>
        /// <param name="data">编码后的报文数据</param>
        /// <returns>写入是否成功</returns>
        Task<bool> WriteGroupValueAsync(string groupAddress, byte[] data);

        /// <summary>
        /// 异步读取组地址值（发送 Read 请求并等待 Response）。
        /// </summary>
        /// <param name="groupAddress">组地址</param>
        /// <param name="timeout">超时时间</param>
        /// <returns>读取到的数据；超时或失败返回 null</returns>
        Task<byte[]?> ReadGroupValueAsync(string groupAddress, TimeSpan timeout);

        /// <summary>
        /// 异步发送 Read 请求（不等待响应）。
        /// </summary>
        /// <param name="groupAddress">组地址</param>
        /// <returns>请求是否发送成功</returns>
        Task<bool> RequestGroupValueAsync(string groupAddress);

        /// <summary>
        /// 异步重连网关（由 GatewayHealthMonitor 调用）。
        /// </summary>
        /// <returns>重连是否成功</returns>
        Task<bool> ReconnectAsync();

        /// <summary>
        /// 更新心跳时间戳（由 GatewayHealthMonitor 调用）。
        /// </summary>
        void UpdateHeartbeat();

        /// <summary>组地址报文接收事件</summary>
        event EventHandler<GroupMessageEventArgs> OnMessageReceived;

        /// <summary>网关状态变更事件</summary>
        event EventHandler<GatewayStateEventArgs> OnStateChanged;
    }
}
