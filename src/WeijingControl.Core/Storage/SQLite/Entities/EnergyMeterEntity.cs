namespace WeijingControl.Core.Storage.SQLite.Entities
{
    /// <summary>
    /// 电表配置实体 — 对应 energy_meters 表。
    /// </summary>
    public class EnergyMeterEntity
    {
        /// <summary>唯一标识（GUID）</summary>
        public string Id { get; set; } = System.Guid.NewGuid().ToString();

        /// <summary>关联设备点位 ID</summary>
        public string PointId { get; set; } = string.Empty;

        /// <summary>电表编号</summary>
        public string MeterId { get; set; } = string.Empty;

        /// <summary>安装位置</summary>
        public string Location { get; set; } = string.Empty;

        /// <summary>设备类型</summary>
        public string DeviceType { get; set; } = string.Empty;

        /// <summary>互感器变比（默认 1.0）</summary>
        public double TransformRatio { get; set; } = 1.0;

        /// <summary>是否启用采集</summary>
        public bool Enabled { get; set; } = true;
    }
}
