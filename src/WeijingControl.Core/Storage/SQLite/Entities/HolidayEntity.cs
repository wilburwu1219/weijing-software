using System;

namespace WeijingControl.Core.Storage.SQLite.Entities
{
    /// <summary>
    /// 节假日实体 — 对应 holidays 表。
    /// </summary>
    public class HolidayEntity
    {
        /// <summary>唯一标识（GUID）</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>日期（ISO 8601 日期字符串）</summary>
        public string Date { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");

        /// <summary>节假日名称</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>类型："public", "lunar", "custom"</summary>
        public string HolidayType { get; set; } = "public";

        /// <summary>适用区域（空表示全局）</summary>
        public string Region { get; set; } = string.Empty;
    }
}
