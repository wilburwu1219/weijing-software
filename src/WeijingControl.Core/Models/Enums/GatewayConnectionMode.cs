namespace WeijingControl.Core.Models.Enums
{
    /// <summary>
    /// KNX 网关连接模式。
    /// </summary>
    public enum GatewayConnectionMode
    {
        /// <summary>组播路由模式 — 无需建立隧道，延迟低，适合局域网多设备。</summary>
        Routing,

        /// <summary>隧道模式 — 点对点连接，兼容性更好，适合单网关场景。</summary>
        Tunneling
    }
}
