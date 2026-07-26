using System;

namespace WeijingControl.Core.Storage.SQLite.Entities
{
    /// <summary>
    /// 设备点位实体 — 对应 device_points 表。
    /// MetadataJson 列存储 Metadata 字典的 JSON 序列化字符串。
    /// </summary>
    public class DevicePointEntity
    {
        /// <summary>唯一标识（GUID）</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>设备名称</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>设备类型（枚举名字符串）</summary>
        public string DeviceType { get; set; } = "Light";

        /// <summary>控制组地址</summary>
        public string ControlAddress { get; set; } = string.Empty;

        /// <summary>状态组地址（可空）</summary>
        public string StatusAddress { get; set; } = string.Empty;

        /// <summary>DPT 类型</summary>
        public string DptType { get; set; } = "DPT 1.001 (Switch)";

        /// <summary>所属区域</summary>
        public string Area { get; set; } = string.Empty;

        /// <summary>所属房间</summary>
        public string Room { get; set; } = string.Empty;

        /// <summary>所属楼层 ID（可空）</summary>
        public string FloorId { get; set; } = string.Empty;

        /// <summary>位置路径（如 "Building1/Floor2/Room3"）</summary>
        public string LocationPath { get; set; } = string.Empty;

        /// <summary>关联网关 ID</summary>
        public string GatewayId { get; set; } = string.Empty;

        /// <summary>ETS 导入设备 ID</summary>
        public string EtsDeviceId { get; set; } = string.Empty;

        /// <summary>值单位</summary>
        public string Unit { get; set; } = string.Empty;

        /// <summary>值范围下限（可空）</summary>
        public double? MinValue { get; set; }

        /// <summary>值范围上限（可空）</summary>
        public double? MaxValue { get; set; }

        /// <summary>是否启用</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>元数据 JSON（存储 Dictionary&lt;string,string&gt; 的序列化字符串）</summary>
        public string MetadataJson { get; set; } = "{}";
    }
}
