using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using Quartz;
using Quartz.Impl.Triggers;
using WeijingControl.Core.Models;
using WeijingControl.Core.Models.Enums;

namespace WeijingControl.Core.Scheduling
{
    /// <summary>
    /// Quartz Trigger 构建器 — 根据 ScheduleTask 配置构建 Quartz 触发器。
    /// 支持 Daily/Weekly/Once 三种触发类型和四种节假日处理模式。
    /// </summary>
    public class TaskTriggerBuilder
    {
        private readonly HolidayCalendarProvider? _holidayProvider;
        private readonly ILogger<TaskTriggerBuilder>? _logger;

        /// <summary>
        /// 构造 Trigger 构建器。
        /// </summary>
        /// <param name="holidayProvider">节假日日历提供者（可空，节假日模式必需）。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public TaskTriggerBuilder(
            HolidayCalendarProvider? holidayProvider = null,
            ILogger<TaskTriggerBuilder>? logger = null)
        {
            _holidayProvider = holidayProvider;
            _logger = logger;
        }

        /// <summary>
        /// 根据 ScheduleTask 构建 Quartz 触发器。
        /// </summary>
        /// <param name="task">定时任务配置。</param>
        /// <returns>Quartz ITrigger 实例。</returns>
        public ITrigger BuildTrigger(ScheduleTask task)
        {
            if (task == null) throw new ArgumentNullException(nameof(task));

            var jobName = !string.IsNullOrEmpty(task.QuartzJobName)
                ? task.QuartzJobName
                : $"task_{task.Id}";
            var jobGroup = !string.IsNullOrEmpty(task.QuartzJobGroup)
                ? task.QuartzJobGroup
                : "weijing_tasks";

            var triggerKey = new TriggerKey($"{jobName}_trigger", jobGroup);

            ITrigger trigger;

            switch (task.TriggerType)
            {
                case TriggerType.Daily:
                    trigger = BuildDailyTrigger(triggerKey, task);
                    break;

                case TriggerType.Weekly:
                    trigger = BuildWeeklyTrigger(triggerKey, task);
                    break;

                case TriggerType.Once:
                    trigger = BuildOnceTrigger(triggerKey, task);
                    break;

                default:
                    _logger?.LogWarning("未知触发类型 {Type}，降级为 Daily", task.TriggerType);
                    trigger = BuildDailyTrigger(triggerKey, task);
                    break;
            }

            // 节假日模式处理
            ApplyHolidayMode(trigger, task);

            _logger?.LogDebug("构建触发器: Name={Name}, Type={Type}, HolidayMode={Mode}",
                jobName, task.TriggerType, task.HolidayMode);

            return trigger;
        }

        /// <summary>
        /// 构建每日触发器。
        /// </summary>
        /// <param name="key">触发器键。</param>
        /// <param name="task">任务配置。</param>
        /// <returns>每日时间间隔触发器。</returns>
        private ITrigger BuildDailyTrigger(TriggerKey key, ScheduleTask task)
        {
            var (hour, minute, second) = ParseTriggerTime(task.TriggerTime);

            return TriggerBuilder.Create()
                .WithIdentity(key)
                .StartNow()
                .WithDailyTimeIntervalSchedule(s =>
                    s.OnEveryDay()
                     .StartingDailyAt(TimeOfDay.HourAndMinuteOfDay(hour, minute))
                     .EndingDailyAfterCount(1))
                .Build();
        }

        /// <summary>
        /// 构建每周触发器。
        /// Weekdays 数组：0=周日, 1=周一, ..., 6=周六
        /// Quartz DayOfWeek：Sunday=0, Monday=1, ..., Saturday=6（与 Weekdays 一致）
        /// </summary>
        /// <param name="key">触发器键。</param>
        /// <param name="task">任务配置。</param>
        /// <returns>每周时间间隔触发器。</returns>
        private ITrigger BuildWeeklyTrigger(TriggerKey key, ScheduleTask task)
        {
            var (hour, minute, _) = ParseTriggerTime(task.TriggerTime);

            // 转换 Weekdays 数组为 Quartz DayOfWeek 列表
            var daysOfWeek = new List<DayOfWeek>();
            if (task.Weekdays != null && task.Weekdays.Length > 0)
            {
                foreach (var wd in task.Weekdays)
                {
                    // Weekdays: 0=Sunday, 1=Monday, ..., 6=Saturday
                    // DayOfWeek: Sunday=0, Monday=1, ..., Saturday=6 — 完全一致
                    if (wd >= 0 && wd <= 6)
                    {
                        daysOfWeek.Add((DayOfWeek)wd);
                    }
                }
            }

            if (daysOfWeek.Count == 0)
            {
                // 默认每天
                _logger?.LogWarning("任务 {Name} 未指定星期几，降级为每日触发", task.Name);
                return BuildDailyTrigger(key, task);
            }

            return TriggerBuilder.Create()
                .WithIdentity(key)
                .StartNow()
                .WithDailyTimeIntervalSchedule(s =>
                    s.OnDaysOfTheWeek(daysOfWeek)
                     .StartingDailyAt(TimeOfDay.HourAndMinuteOfDay(hour, minute))
                     .EndingDailyAfterCount(1))
                .Build();
        }

        /// <summary>
        /// 构建一次性触发器。
        /// TriggerTime 格式为 "yyyy-MM-dd HH:mm:ss"。
        /// </summary>
        /// <param name="key">触发器键。</param>
        /// <param name="task">任务配置。</param>
        /// <returns>简单触发器。</returns>
        private ITrigger BuildOnceTrigger(TriggerKey key, ScheduleTask task)
        {
            // Once 模式的 TriggerTime 格式为 "yyyy-MM-dd HH:mm:ss"
            DateTime triggerDateTime;
            if (!DateTime.TryParse(task.TriggerTime, out triggerDateTime))
            {
                _logger?.LogWarning("无法解析一次性触发时间: {Time}，降级为当前时间+1分钟", task.TriggerTime);
                triggerDateTime = DateTime.Now.AddMinutes(1);
            }

            var offset = new DateTimeOffset(triggerDateTime);

            return TriggerBuilder.Create()
                .WithIdentity(key)
                .StartAt(offset)
                .WithSimpleSchedule(s => s
                    .WithRepeatCount(0)
                    .WithInterval(TimeSpan.FromSeconds(1)))
                .Build();
        }

        /// <summary>
        /// 应用节假日模式到触发器。
        /// SkipOnHoliday → 设置 ModifiedByCalendar
        /// OnlyOnHoliday → 在 Job 执行时检查（此处在 trigger 的 JobDataMap 中标记）
        /// ShiftToWorkday → 在 Job 执行时检查（此处在 trigger 的 JobDataMap 中标记）
        /// </summary>
        /// <param name="trigger">原始触发器。</param>
        /// <param name="task">任务配置。</param>
        private void ApplyHolidayMode(ITrigger trigger, ScheduleTask task)
        {
            if (task.HolidayMode == HolidayMode.None) return;
            if (_holidayProvider == null)
            {
                _logger?.LogWarning("节假日模式 {Mode} 需要 HolidayCalendarProvider，但未提供",
                    task.HolidayMode);
                return;
            }

            switch (task.HolidayMode)
            {
                case HolidayMode.SkipOnHoliday:
                    // Quartz 通过 ModifiedByCalendar 排除节假日
                    // 需要在调度器中注册日历后引用
                    // 将 calendar 名称存入 JobDataMap，实际注册由 QuartzTaskScheduler 完成
                    var calendarName = $"holiday_{DateTime.UtcNow.Year}";
                    trigger.JobDataMap.Put("_calendarName", calendarName);
                    _logger?.LogDebug("任务 {Name} 启用节假日跳过: Calendar={Calendar}",
                        task.Name, calendarName);
                    break;

                case HolidayMode.OnlyOnHoliday:
                    // 只有节假日才触发 — 在 Job 执行时检查
                    // 在 JobDataMap 中标记，TaskJob 执行前检查是否为节假日
                    trigger.JobDataMap.Put("_holidayMode", "OnlyOnHoliday");
                    _logger?.LogDebug("任务 {Name} 启用仅节假日模式", task.Name);
                    break;

                case HolidayMode.ShiftToWorkday:
                    // 节假日顺延到工作日 — 在 Job 执行时检查
                    trigger.JobDataMap.Put("_holidayMode", "ShiftToWorkday");
                    _logger?.LogDebug("任务 {Name} 启用顺延到工作日模式", task.Name);
                    break;
            }
        }

        /// <summary>
        /// 解析触发时间字符串。
        /// Daily/Weekly: "HH:mm:ss" → (hour, minute, second)
        /// Once: "yyyy-MM-dd HH:mm:ss" → 使用时间部分
        /// </summary>
        /// <param name="triggerTime">触发时间字符串。</param>
        /// <returns>(hour, minute, second) 元组。</returns>
        private static (int hour, int minute, int second) ParseTriggerTime(string triggerTime)
        {
            if (string.IsNullOrWhiteSpace(triggerTime))
            {
                return (8, 0, 0); // 默认 08:00:00
            }

            // 尝试解析 "HH:mm:ss" 或 "HH:mm"
            var parts = triggerTime.Split(new[] { ':', ' ' }, StringSplitOptions.RemoveEmptyEntries);

            int hour = 8, minute = 0, second = 0;

            if (parts.Length >= 1 && int.TryParse(parts[0], out int h))
            {
                hour = Math.Max(0, Math.Min(23, h));
            }

            if (parts.Length >= 2 && int.TryParse(parts[1], out int m))
            {
                minute = Math.Max(0, Math.Min(59, m));
            }

            if (parts.Length >= 3 && int.TryParse(parts[2], out int s))
            {
                second = Math.Max(0, Math.Min(59, s));
            }

            return (hour, minute, second);
        }
    }
}
