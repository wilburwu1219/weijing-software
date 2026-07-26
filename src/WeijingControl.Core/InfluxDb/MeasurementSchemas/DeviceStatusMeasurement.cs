namespace WeijingControl.Core.InfluxDb.MeasurementSchemas
{
    /// <summary>
    /// 设备状态 Measurement 定义。
    /// 对应 InfluxDB bucket: weijing_status（保留 90 天）。
    /// </summary>
    public static class DeviceStatusMeasurement
    {
        /// <summary>Measurement 名称</summary>
        public const string Name = "device_status";

        // === Tag keys ===
        /// <summary>设备点位 ID</summary>
        public const string TagPointId = "point_id";
        /// <summary>设备类型</summary>
        public const string TagDeviceType = "device_type";
        /// <summary>位置路径</summary>
        public const string TagLocation = "location";

        // === Field keys ===
        /// <summary>当前值</summary>
        public const string FieldValue = "value";
        /// <summary>状态描述</summary>
        public const string FieldStatus = "status";

        // === Timestamp ===
        /// <summary>时间戳字段（记录时间，UTC 毫秒精度）</summary>
        public const string TimestampField = "timestamp";
    }
}
