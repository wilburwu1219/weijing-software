namespace WeijingControl.Core.InfluxDb.MeasurementSchemas
{
    /// <summary>
    /// KNX 报文日志 Measurement 定义。
    /// 对应 InfluxDB bucket: weijing_knx（保留 1095 天）。
    /// </summary>
    public static class TelegramLogMeasurement
    {
        /// <summary>Measurement 名称</summary>
        public const string Name = "knx_telegram_log";

        // === Tag keys ===
        /// <summary>来源网关 ID</summary>
        public const string TagGatewayId = "gateway_id";
        /// <summary>报文方向</summary>
        public const string TagDirection = "direction";
        /// <summary>源物理地址</summary>
        public const string TagSourceAddr = "source_addr";
        /// <summary>目标组地址</summary>
        public const string TagDestAddr = "dest_addr";

        // === Field keys ===
        /// <summary>原始数据（HEX）</summary>
        public const string FieldRawData = "raw_data";
        /// <summary>解码值</summary>
        public const string FieldDecodedValue = "decoded_value";
        /// <summary>DPT 类型</summary>
        public const string FieldDptType = "dpt_type";

        // === Timestamp ===
        /// <summary>时间戳字段（记录时间，UTC 毫秒精度）</summary>
        public const string TimestampField = "timestamp";
    }
}
