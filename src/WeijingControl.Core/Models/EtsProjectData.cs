using System;
using System.Collections.Generic;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// ETS 项目解析结果模型 — 包含从 .knxproj 文件解析出的完整项目数据。
    /// </summary>
    public class EtsProjectData
    {
        /// <summary>项目名称</summary>
        public string ProjectName { get; set; } = string.Empty;

        /// <summary>ETS 项目版本（如 "5.7", "6.0"）</summary>
        public string Version { get; set; } = string.Empty;

        /// <summary>建筑结构列表</summary>
        public List<EtsBuildingStructure> Buildings { get; set; } = new List<EtsBuildingStructure>();

        /// <summary>组地址列表</summary>
        public List<EtsGroupAddress> GroupAddresses { get; set; } = new List<EtsGroupAddress>();

        /// <summary>导出时间</summary>
        public DateTime ExportTime { get; set; } = DateTime.UtcNow;
    }
}
