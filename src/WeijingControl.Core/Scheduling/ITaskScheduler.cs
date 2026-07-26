using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Scheduling
{
    /// <summary>
    /// 任务执行完成事件参数。
    /// </summary>
    public class TaskExecutedEventArgs : EventArgs
    {
        /// <summary>任务 ID</summary>
        public string TaskId { get; }

        /// <summary>任务名称</summary>
        public string TaskName { get; }

        /// <summary>执行时间（UTC）</summary>
        public DateTime ExecutedAt { get; } = DateTime.UtcNow;

        /// <summary>是否成功</summary>
        public bool Success { get; }

        /// <summary>错误信息（失败时）</summary>
        public string? ErrorMessage { get; }

        /// <summary>
        /// 构造任务执行事件参数。
        /// </summary>
        /// <param name="taskId">任务 ID。</param>
        /// <param name="taskName">任务名称。</param>
        /// <param name="success">是否成功。</param>
        /// <param name="errorMessage">错误信息。</param>
        public TaskExecutedEventArgs(string taskId, string taskName, bool success, string? errorMessage = null)
        {
            TaskId = taskId ?? string.Empty;
            TaskName = taskName ?? string.Empty;
            Success = success;
            ErrorMessage = errorMessage;
        }
    }

    /// <summary>
    /// 任务调度器接口 — 基于 Quartz 实现的定时任务调度。
    /// 支持 20000+ 任务、每日/每周/指定日期触发、节假日处理和动态增删。
    /// </summary>
    public interface ITaskScheduler : IDisposable
    {
        /// <summary>调度器是否正在运行</summary>
        bool IsRunning { get; }

        /// <summary>任务执行完成事件</summary>
        event EventHandler<TaskExecutedEventArgs>? OnTaskExecuted;

        /// <summary>
        /// 启动调度器 — 从 SQLite 加载所有 Enabled 任务注册到 Quartz。
        /// </summary>
        /// <returns>启动任务。</returns>
        Task StartAsync();

        /// <summary>
        /// 停止调度器 — 关闭 Quartz Scheduler。
        /// </summary>
        /// <returns>停止任务。</returns>
        Task StopAsync();

        /// <summary>
        /// 注册新任务到 Quartz。
        /// </summary>
        /// <param name="task">定时任务配置（含 Actions）。</param>
        /// <returns>Quartz JobName。</returns>
        Task<string> ScheduleTaskAsync(ScheduleTask task);

        /// <summary>
        /// 从 Quartz 移除任务。
        /// </summary>
        /// <param name="jobId">Quartz JobName 或任务 ID。</param>
        /// <returns>移除任务。</returns>
        Task UnscheduleTaskAsync(string jobId);

        /// <summary>
        /// 更新任务触发规则（先移除再重新注册）。
        /// </summary>
        /// <param name="task">更新后的任务配置。</param>
        /// <returns>更新任务。</returns>
        Task RescheduleTaskAsync(ScheduleTask task);

        /// <summary>
        /// 获取所有已调度任务列表。
        /// </summary>
        /// <returns>已调度的任务列表。</returns>
        Task<List<ScheduleTask>> GetAllScheduledTasksAsync();
    }
}
