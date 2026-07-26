using System.Collections.Generic;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// ETS 建筑结构模型 — 表示从 ETS 项目中解析出的建筑层级结构（楼栋→楼层→房间）。
    /// </summary>
    public class EtsBuildingStructure
    {
        /// <summary>结构节点名称</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>节点类型（"Building", "Floor", "Room", "Device"）</summary>
        public string Type { get; set; } = string.Empty;

        /// <summary>子节点列表（递归结构）</summary>
        public List<EtsBuildingStructure> Children { get; set; } = new List<EtsBuildingStructure>();
    }
}
