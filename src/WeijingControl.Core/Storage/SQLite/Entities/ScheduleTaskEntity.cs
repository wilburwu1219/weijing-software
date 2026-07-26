using System;

namespace WeijingControl.Core.Storage.SQLite.Entities
{
    /// <summary>
    /// 定时任务实体 — 对应 schedule_tasks 表。
    /// WeekdaysJson 列存储 Weekdays 数组的 JSON 序列化字符串。
    /// </summary>
    public class ScheduleTaskEntity
    {
        /// <summary>唯一标识（GUID）</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>任务名称</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>触发类型："Daily", "Weekly", "Once"</summary>
        public string TriggerType { get; set; } = "Daily";

        /// <summary>触发时间</summary>
        public string TriggerTime { get; set; } = "08:00:00";

        /// <summary>星期几 JSON（如 "[1,3,5]"，0=周日）</summary>
        public string WeekdaysJson { get; set; } = "[]";

        /// <summary>节假日模式："None", "SkipOnHoliday", "OnlyOnHoliday", "ShiftToWorkday"</summary>
        public string HolidayMode { get; set; } = "None";

        /// <summary>是否启用</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>创建者</summary>
        public string Creator { get; set; } = "admin";

        /// <summary>重复规则描述</summary>
        public string RepeatRule { get; set; } = string.Empty;

        /// <summary>Quartz 任务名称</summary>
        public string QuartzJobName { get; set; } = string.Empty;

        /// <summary>Quartz 任务组名</summary>
        public string QuartzJobGroup { get; set; } = string.Empty;

        /// <summary>创建时间（UTC ISO 8601 字符串）</summary>
        public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("o");
    }
}
