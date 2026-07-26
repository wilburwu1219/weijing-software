namespace WeijingControl.Core.Models.Enums
{
    /// <summary>
    /// 定时任务节假日处理模式。
    /// </summary>
    public enum HolidayMode
    {
        /// <summary>不处理 — 节假日正常触发。</summary>
        None,

        /// <summary>节假日跳过 — 节假日不触发任务。</summary>
        SkipOnHoliday,

        /// <summary>仅节假日 — 只在节假日触发。</summary>
        OnlyOnHoliday,

        /// <summary>顺延到工作日 — 节假日顺延到下一个工作日触发。</summary>
        ShiftToWorkday
    }
}
