using System;
using System.Threading.Tasks;

namespace WeijingControl.Core.Energy
{
    /// <summary>
    /// 能耗采集完成事件参数。
    /// </summary>
    public class EnergyCollectedEventArgs : EventArgs
    {
        /// <summary>电表 ID</summary>
        public string MeterId { get; }

        /// <summary>关联设备点位 ID</summary>
        public string PointId { get; }

        /// <summary>采集到的能耗值</summary>
        public double Value { get; }

        /// <summary>单位（如 kWh）</summary>
        public string Unit { get; }

        /// <summary>采集时间（UTC）</summary>
        public DateTime Timestamp { get; } = DateTime.UtcNow;

        /// <summary>
        /// 构造能耗采集事件参数。
        /// </summary>
        /// <param name="meterId">电表 ID。</param>
        /// <param name="pointId">点位 ID。</param>
        /// <param name="value">能耗值。</param>
        /// <param name="unit">单位。</param>
        public EnergyCollectedEventArgs(string meterId, string pointId, double value, string unit = "kWh")
        {
            MeterId = meterId ?? string.Empty;
            PointId = pointId ?? string.Empty;
            Value = value;
            Unit = unit ?? "kWh";
        }
    }

    /// <summary>
    /// 能耗采集接口 — 通过 KNX 总线采集电表读数并写入 InfluxDB。
    /// 支持实时增量采集（订阅总线报文）和定时全量采集（PeriodicTimer 主动读取）。
    /// </summary>
    public interface IEnergyCollector : IDisposable
    {
        /// <summary>是否正在运行</summary>
        bool IsRunning { get; }

        /// <summary>能耗采集完成事件</summary>
        event EventHandler<EnergyCollectedEventArgs>? OnEnergyCollected;

        /// <summary>
        /// 异步启动能耗采集。
        /// 加载电表配置 → 订阅事件 → 启动定时器。
        /// </summary>
        /// <returns>启动任务。</returns>
        Task StartAsync();

        /// <summary>
        /// 异步停止能耗采集。
        /// </summary>
        /// <returns>停止任务。</returns>
        Task StopAsync();

        /// <summary>
        /// 采集单个电表的当前读数。
        /// 通过 KNX 网关发送 Read 请求并等待响应。
        /// </summary>
        /// <param name="meter">电表配置。</param>
        /// <returns>采集到的能耗值；失败返回 null。</returns>
        Task<double?> CollectReadingAsync(Models.EnergyMeter meter);
    }
}
