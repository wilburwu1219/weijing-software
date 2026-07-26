namespace WeijingControl.Core.Models.Enums
{
    /// <summary>
    /// 能耗数据来源类型。
    /// </summary>
    public enum EnergyDataSource
    {
        /// <summary>KNX 总线采集 — 通过 KNX 网关读取电表数据。</summary>
        KnxBus,

        /// <summary>Modbus 采集 — 通过 Modbus 协议直接读取电表。</summary>
        Modbus,

        /// <summary>手动录入 — 运维人员手动输入读数。</summary>
        Manual
    }
}
