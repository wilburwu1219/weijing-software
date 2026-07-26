namespace WeijingControl.Core.Models.Enums
{
    /// <summary>
    /// 多网关负载均衡策略。
    /// </summary>
    public enum LoadBalanceStrategy
    {
        /// <summary>轮询 — 按顺序循环分配网关。</summary>
        RoundRobin,

        /// <summary>最低负载 — 优先选择当前连接数最少的网关。</summary>
        LeastLoad,

        /// <summary>最近优先 — 选择最近一次成功通信的网关。</summary>
        Nearest
    }
}
