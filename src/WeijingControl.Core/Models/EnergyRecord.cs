using System;
using WeijingControl.Core.Models.Enums;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// 能耗记录模型 — 表示一条能耗读数记录，用于写入 InfluxDB。
    /// </summary>
    public class EnergyRecord
    {
        /// <summary>记录时间戳（UTC）</summary>
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        /// <summary>电表 ID</summary>
        public string MeterId { get; set; } = string.Empty;

        /// <summary>关联设备点位 ID</summary>
        public string PointId { get; set; } = string.Empty;

        /// <summary>安装位置</summary>
        public string Location { get; set; } = string.Empty;

        /// <summary>设备类型</summary>
        public string DeviceType { get; set; } = string.Empty;

        /// <summary>能耗值</summary>
        public double Value { get; set; }

        /// <summary>单位（默认 kWh）</summary>
        public string Unit { get; set; } = "kWh";

        /// <summary>数据来源</summary>
        public EnergyDataSource DataSource { get; set; } = EnergyDataSource.KnxBus;
    }
}
