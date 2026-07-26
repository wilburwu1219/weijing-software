namespace WeijingControl.Core.Models.Enums
{
    /// <summary>
    /// 场景触发来源。
    /// </summary>
    public enum SceneTriggerSource
    {
        /// <summary>手动触发 — 用户界面点击执行。</summary>
        Manual,

        /// <summary>硬件触发 — KNX 总线硬件按键触发。</summary>
        Hardware,

        /// <summary>软件触发 — API 或其他软件模块调用。</summary>
        Software,

        /// <summary>定时触发 — 关联定时任务自动执行。</summary>
        Schedule
    }
}
