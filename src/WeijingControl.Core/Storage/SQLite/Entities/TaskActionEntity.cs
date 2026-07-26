using System;

namespace WeijingControl.Core.Storage.SQLite.Entities
{
    /// <summary>
    /// 任务动作实体 — 对应 task_actions 表。
    /// </summary>
    public class TaskActionEntity
    {
        /// <summary>唯一标识（GUID）</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>关联定时任务 ID</summary>
        public string TaskId { get; set; } = string.Empty;

        /// <summary>关联设备点位 ID</summary>
        public string PointId { get; set; } = string.Empty;

        /// <summary>设备点位名称（冗余）</summary>
        public string PointName { get; set; } = string.Empty;

        /// <summary>目标值</summary>
        public string TargetValue { get; set; } = string.Empty;

        /// <summary>执行顺序</summary>
        public int SortOrder { get; set; } = 0;
    }
}
