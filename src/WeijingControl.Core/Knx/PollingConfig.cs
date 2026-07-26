using System;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// 轮询引擎配置 — 控制全点位轮询的行为参数。
    /// </summary>
    public class PollingConfig
    {
        /// <summary>全量轮询间隔（秒，默认 300 = 5 分钟）</summary>
        public int PollingIntervalSec { get; set; } = 300;

        /// <summary>最大并发读取数（默认 10，防止总线拥塞）</summary>
        public int MaxConcurrency { get; set; } = 10;

        /// <summary>单次读取超时（秒，默认 5）</summary>
        public int RequestTimeoutSec { get; set; } = 5;

        /// <summary>失败重试次数（默认 2）</summary>
        public int RetryCount { get; set; } = 2;

        /// <summary>是否启用增量同步（订阅实时报文自动更新状态，默认 true）</summary>
        public bool EnableIncrementalSync { get; set; } = true;

        /// <summary>启动时是否立即执行一次全量轮询（默认 true）</summary>
        public bool PollOnStart { get; set; } = true;

        /// <summary>轮询批次间隔（毫秒，每批之间的延迟，默认 100ms）</summary>
        public int BatchDelayMs { get; set; } = 100;

        /// <summary>
        /// 创建默认配置实例。
        /// </summary>
        /// <returns>默认轮询配置</returns>
        public static PollingConfig Default() => new();
    }
}
