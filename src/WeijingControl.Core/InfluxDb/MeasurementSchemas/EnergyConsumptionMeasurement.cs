namespace WeijingControl.Core.InfluxDb.MeasurementSchemas
{
    /// <summary>
    /// 能耗采集 Measurement 定义。
    /// 对应 InfluxDB bucket: weijing_energy（保留 1095 天）。
    /// </summary>
    public static class EnergyConsumptionMeasurement
    {
        /// <summary>Measurement 名称</summary>
        public const string Name = "energy_consumption";

        // === Tag keys ===
        /// <summary>电表 ID</summary>
        public const string TagMeterId = "meter_id";
        /// <summary>安装位置</summary>
        public const string TagLocation = "location";
        /// <summary>设备类型</summary>
        public const string TagDeviceType = "device_type";
        /// <summary>数据来源</summary>
        public const string TagDataSource = "data_source";

        // === Field keys ===
        /// <summary>能耗值</summary>
        public const string FieldValue = "value";
        /// <summary>单位</summary>
        public const string FieldUnit = "unit";

        // === Timestamp ===
        /// <summary>时间戳字段（记录时间，UTC 毫秒精度）</summary>
        public const string TimestampField = "timestamp";
    }
}
