using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Knx
{
    /// <summary>
    /// 轮询引擎接口 — 全点位状态轮询 + 增量同步。
    /// 定期向所有设备点位的状态地址发送 Read 请求，
    /// 同时订阅实时报文实现增量状态更新。
    /// </summary>
    public interface IPollingEngine : IDisposable
    {
        /// <summary>是否正在运行</summary>
        bool IsRunning { get; }

        /// <summary>轮询配置</summary>
        PollingConfig Config { get; }

        /// <summary>
        /// 启动轮询引擎。
        /// </summary>
        /// <returns>启动任务</returns>
        Task StartAsync();

        /// <summary>
        /// 停止轮询引擎。
        /// </summary>
        /// <returns>停止任务</returns>
        Task StopAsync();

        /// <summary>
        /// 手动触发一次全量轮询。
        /// </summary>
        /// <returns>轮询任务</returns>
        Task<PollingResult> PollOnceAsync();

        /// <summary>
        /// 设置设备点位提供者（返回当前所有需要轮询的设备点位列表）。
        /// </summary>
        /// <param name="provider">设备点位提供回调</param>
        void SetDevicePointsProvider(Func<IEnumerable<DevicePoint>> provider);

        /// <summary>
        /// 设置点位值更新回调（当点位状态更新时调用）。
        /// </summary>
        /// <param name="handler">更新回调（参数：设备点位、解码后的值）</param>
        void SetPointUpdatedHandler(Action<DevicePoint, string> handler);

        /// <summary>轮询进度事件（在全量轮询过程中周期性触发）</summary>
        event EventHandler<PollingProgressEventArgs>? OnPollingProgress;

        /// <summary>点位状态更新事件（增量同步和轮询响应都触发）</summary>
        event EventHandler<PointUpdatedEventArgs>? OnPointUpdated;
    }

    /// <summary>
    /// 轮询进度事件参数。
    /// </summary>
    public class PollingProgressEventArgs : EventArgs
    {
        /// <summary>总点位数</summary>
        public int Total { get; }

        /// <summary>已完成数</summary>
        public int Completed { get; }

        /// <summary>失败数</summary>
        public int Failed { get; }

        /// <summary>是否完成</summary>
        public bool IsCompleted { get; }

        /// <summary>进度百分比（0-100）</summary>
        public double Percentage => Total > 0 ? (double)Completed / Total * 100 : 0;

        /// <summary>
        /// 构造轮询进度事件参数。
        /// </summary>
        public PollingProgressEventArgs(int total, int completed, int failed, bool isCompleted)
        {
            Total = total;
            Completed = completed;
            Failed = failed;
            IsCompleted = isCompleted;
        }
    }

    /// <summary>
    /// 点位状态更新事件参数。
    /// </summary>
    public class PointUpdatedEventArgs : EventArgs
    {
        /// <summary>设备点位 ID</summary>
        public string PointId { get; }

        /// <summary>设备点位名称</summary>
        public string PointName { get; }

        /// <summary>组地址</summary>
        public string GroupAddress { get; }

        /// <summary>解码后的值</summary>
        public string DecodedValue { get; }

        /// <summary>原始数据（HEX）</summary>
        public string RawHex { get; }

        /// <summary>DPT 类型</summary>
        public string DptType { get; }

        /// <summary>更新时间（UTC）</summary>
        public DateTime Timestamp { get; } = DateTime.UtcNow;

        /// <summary>
        /// 构造点位更新事件参数。
        /// </summary>
        public PointUpdatedEventArgs(string pointId, string pointName, string groupAddress,
            string decodedValue, string rawHex, string dptType)
        {
            PointId = pointId ?? string.Empty;
            PointName = pointName ?? string.Empty;
            GroupAddress = groupAddress ?? string.Empty;
            DecodedValue = decodedValue ?? string.Empty;
            RawHex = rawHex ?? string.Empty;
            DptType = dptType ?? string.Empty;
        }
    }

    /// <summary>
    /// 轮询结果。
    /// </summary>
    public class PollingResult
    {
        /// <summary>总点位数</summary>
        public int Total { get; set; }

        /// <summary>成功请求数</summary>
        public int Success { get; set; }

        /// <summary>失败数</summary>
        public int Failed { get; set; }

        /// <summary>耗时</summary>
        public TimeSpan Duration { get; set; }

        /// <summary>是否成功</summary>
        public bool IsSuccess => Failed == 0;
    }
}
