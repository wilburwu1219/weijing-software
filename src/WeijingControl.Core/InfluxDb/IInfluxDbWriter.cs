using System.Collections.Generic;
using System.Threading.Tasks;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.InfluxDb
{
    /// <summary>
    /// InfluxDB 写入接口 — 定义报文日志、能耗和设备状态的写入与查询操作。
    /// </summary>
    public interface IInfluxDbWriter
    {
        /// <summary>写入 KNX 报文日志</summary>
        /// <param name="entry">报文日志条目</param>
        Task WriteTelegramLog(TelegramLogEntry entry);

        /// <summary>写入能耗记录</summary>
        /// <param name="record">能耗记录</param>
        Task WriteEnergy(EnergyRecord record);

        /// <summary>写入设备状态</summary>
        /// <param name="point">设备点位</param>
        /// <param name="status">状态描述</param>
        Task WriteDeviceStatus(DevicePoint point, string status);

        /// <summary>刷新缓冲区，将待写入数据立即提交</summary>
        Task Flush();

        /// <summary>执行 Flux 查询并返回反序列化结果</summary>
        /// <typeparam name="T">结果类型</typeparam>
        /// <param name="flux">Flux 查询字符串</param>
        /// <returns>查询结果列表</returns>
        Task<List<T>> Query<T>(string flux) where T : class, new();
    }
}
