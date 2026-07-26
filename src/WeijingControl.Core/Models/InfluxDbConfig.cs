namespace WeijingControl.Core.Models
{
    /// <summary>
    /// InfluxDB 时序数据库配置模型。
    /// 对应 appsettings.json 中 "InfluxDb" 配置节。
    /// 管理 KNX 报文日志、能耗数据、设备状态三大 Bucket 的连接与写入参数。
    /// </summary>
    public class InfluxDbConfig
    {
        /// <summary>InfluxDB 2.x 服务地址（如 http://localhost:8086）。</summary>
        public string Url { get; set; } = "http://localhost:8086";

        /// <summary>InfluxDB API Token（需 All Access 或对应 Bucket 读写权限）。</summary>
        public string Token { get; set; } = string.Empty;

        /// <summary>InfluxDB 组织名称。</summary>
        public string Org { get; set; } = "weijing";

        /// <summary>KNX 报文日志 Bucket（保留 1095 天 / 3 年）。</summary>
        public string BucketKnx { get; set; } = "weijing_knx";

        /// <summary>能耗数据 Bucket（保留 1095 天 / 3 年）。</summary>
        public string BucketEnergy { get; set; } = "weijing_energy";

        /// <summary>设备状态快照 Bucket（保留 90 天）。</summary>
        public string BucketStatus { get; set; } = "weijing_status";

        /// <summary>数据保留天数（默认 1095 天 = 3 年）。</summary>
        public int RetentionDays { get; set; } = 1095;

        /// <summary>批量写入大小（每批最大记录数，默认 1000）。</summary>
        public int BatchSize { get; set; } = 1000;

        /// <summary>批量刷新间隔（秒，默认 1 秒）。</summary>
        public int FlushIntervalSec { get; set; } = 1;

        /// <summary>
        /// 根据数据类别获取对应的 Bucket 名称。
        /// </summary>
        /// <param name="category">数据类别：knx / energy / status</param>
        /// <returns>对应 Bucket 名称。</returns>
        public string GetBucket(string category)
        {
            return category switch
            {
                "knx" => BucketKnx,
                "energy" => BucketEnergy,
                "status" => BucketStatus,
                _ => BucketKnx
            };
        }
    }
}
