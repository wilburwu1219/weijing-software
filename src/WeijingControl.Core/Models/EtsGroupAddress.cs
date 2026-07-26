namespace WeijingControl.Core.Models
{
    /// <summary>
    /// ETS 组地址模型 — 表示从 ETS 项目中解析出的单个组地址定义。
    /// </summary>
    public class EtsGroupAddress
    {
        /// <summary>组地址（如 "1/1/1"）</summary>
        public string Address { get; set; } = string.Empty;

        /// <summary>组地址名称</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>DPT 类型（如 "DPT 1.001 (Switch)"）</summary>
        public string DptType { get; set; } = string.Empty;

        /// <summary>描述信息</summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>所属建筑部分引用 ID</summary>
        public string BuildingPartRef { get; set; } = string.Empty;
    }
}
