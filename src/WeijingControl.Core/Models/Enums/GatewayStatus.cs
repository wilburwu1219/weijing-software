namespace WeijingControl.Core.Models.Enums
{
    /// <summary>
    /// 网关运行时状态。
    /// </summary>
    public enum GatewayStatus
    {
        /// <summary>已断开连接。</summary>
        Disconnected,

        /// <summary>正在连接中。</summary>
        Connecting,

        /// <summary>已连接且正常通信。</summary>
        Connected,

        /// <summary>连接异常或通信错误。</summary>
        Error
    }
}
