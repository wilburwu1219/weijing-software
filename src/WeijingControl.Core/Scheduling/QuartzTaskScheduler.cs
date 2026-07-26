using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Quartz;
using Quartz.Impl;
using Quartz.Impl.Calendar;
using WeijingControl.Core.Dpt;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models;
using WeijingControl.Core.Models.Enums;
using WeijingControl.Core.Storage.SQLite.Entities;
using WeijingControl.Core.Storage.SQLite.Repositories;

namespace WeijingControl.Core.Scheduling
{
    /// <summary>
    /// Quartz 任务调度器实现 — 基于 Quartz.NET 实现的定时任务调度。
    /// 使用 RamJobStore（内存存储），启动时从 SQLite 加载所有 Enabled 任务。
    /// 支持 20000+ 任务、节假日处理、动态增删和执行事件通知。
    /// </summary>
    public class QuartzTaskScheduler : ITaskScheduler
    {
        private readonly IScheduleTaskRepository _taskRepository;
        private readonly IHolidayRepository _holidayRepository;
        private readonly IGatewayManager _gatewayManager;
        private readonly IDptProcessor _dptProcessor;
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<QuartzTaskScheduler>? _logger;

        private IScheduler? _scheduler;
        private readonly TaskTriggerBuilder _triggerBuilder;
        private readonly HolidayCalendarProvider _holidayProvider;

        /// <summary>任务 ID → ScheduleTask 映射（内存缓存）</summary>
        private readonly ConcurrentDictionary<string, ScheduleTask> _scheduledTasks = new();

        private bool _isRunning;
        private volatile bool _disposed;

        /// <inheritdoc/>
        public bool IsRunning => _isRunning;

        /// <inheritdoc/>
        public event EventHandler<TaskExecutedEventArgs>? OnTaskExecuted;

        /// <summary>
        /// 构造 Quartz 调度器。
        /// </summary>
        /// <param name="taskRepository">定时任务仓储。</param>
        /// <param name="holidayRepository">节假日仓储。</param>
        /// <param name="gatewayManager">KNX 网关管理器。</param>
        /// <param name="dptProcessor">DPT 处理器。</param>
        /// <param name="serviceProvider">服务提供者（用于 Job 依赖注入）。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public QuartzTaskScheduler(
            IScheduleTaskRepository taskRepository,
            IHolidayRepository holidayRepository,
            IGatewayManager gatewayManager,
            IDptProcessor dptProcessor,
            IServiceProvider serviceProvider,
            ILogger<QuartzTaskScheduler>? logger = null)
        {
            _taskRepository = taskRepository ?? throw new ArgumentNullException(nameof(taskRepository));
            _holidayRepository = holidayRepository ?? throw new ArgumentNullException(nameof(holidayRepository));
            _gatewayManager = gatewayManager ?? throw new ArgumentNullException(nameof(gatewayManager));
            _dptProcessor = dptProcessor ?? throw new ArgumentNullException(nameof(dptProcessor));
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _logger = logger;

            _holidayProvider = new HolidayCalendarProvider(_holidayRepository, null);
            _triggerBuilder = new TaskTriggerBuilder(_holidayProvider, null);
        }

        /// <inheritdoc/>
        public async Task StartAsync()
        {
            if (_isRunning)
            {
                _logger?.LogWarning("QuartzTaskScheduler 已在运行中");
                return;
            }

            _logger?.LogInformation("启动 Quartz 任务调度器...");

            // 创建 Quartz Scheduler
            var factory = new StdSchedulerFactory();
            _scheduler = await factory.GetScheduler();

            // 注册节假日日历到调度器
            await RegisterHolidayCalendarsAsync();

            // 从 SQLite 加载所有 Enabled 任务
            var taskEntities = await _taskRepository.GetEnabledTasksAsync();

            _logger?.LogInformation("从数据库加载 {Count} 个启用的定时任务", taskEntities.Count);

            // 逐个注册到 Quartz
            foreach (var entity in taskEntities)
            {
                try
                {
                    var task = ConvertEntityToTask(entity);
                    await ScheduleTaskAsync(task);
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "注册任务失败: Id={Id}, Name={Name}", entity.Id, entity.Name);
                }
            }

            // 启动调度器
            await _scheduler.Start();
            _isRunning = true;

            _logger?.LogInformation("Quartz 任务调度器已启动，已注册 {Count} 个任务", _scheduledTasks.Count);
        }

        /// <inheritdoc/>
        public async Task StopAsync()
        {
            if (!_isRunning || _scheduler == null) return;

            _logger?.LogInformation("停止 Quartz 任务调度器...");

            await _scheduler.Shutdown(waitForJobsToComplete: false);
            _isRunning = false;
            _scheduledTasks.Clear();

            _logger?.LogInformation("Quartz 任务调度器已停止");
        }

        /// <inheritdoc/>
        public async Task<string> ScheduleTaskAsync(ScheduleTask task)
        {
            if (task == null) throw new ArgumentNullException(nameof(task));
            if (_scheduler == null) throw new InvalidOperationException("调度器未启动");

            var jobName = $"task_{task.Id}";
            var jobGroup = "weijing_tasks";
            task.QuartzJobName = jobName;
            task.QuartzJobGroup = jobGroup;

            // 序列化 Actions 到 JobDataMap
            var actionsJson = JsonConvert.SerializeObject(task.Actions ?? new List<TaskAction>());

            // 构建 JobDetail
            var jobDetail = JobBuilder.Create<TaskJob>()
                .WithIdentity(jobName, jobGroup)
                .UsingJobData(TaskJob.KeyTaskId, task.Id)
                .UsingJobData(TaskJob.KeyTaskName, task.Name)
                .UsingJobData(TaskJob.KeyActionsJson, actionsJson)
                .UsingJobData(TaskJob.KeyServiceProvider, string.Empty) // 占位，实际通过 SPI 注入
                .StoreDurably()
                .Build();

            // 注入 IServiceProvider 到 JobDataMap
            jobDetail.JobDataMap.Put(TaskJob.KeyServiceProvider, _serviceProvider);

            // 节假日模式标记
            if (task.HolidayMode != HolidayMode.None)
            {
                jobDetail.JobDataMap.Put("_holidayMode", task.HolidayMode.ToString());
            }

            // 构建 Trigger
            var trigger = _triggerBuilder.BuildTrigger(task);

            // 注册到调度器
            await _scheduler.ScheduleJob(jobDetail, trigger);

            // 缓存任务
            _scheduledTasks[task.Id] = task;

            _logger?.LogInformation("任务已注册: Name={Name}, TriggerType={Type}, JobName={JobName}",
                task.Name, task.TriggerType, jobName);

            return jobName;
        }

        /// <inheritdoc/>
        public async Task UnscheduleTaskAsync(string jobId)
        {
            if (_scheduler == null) return;

            // 尝试作为 Quartz JobName 或任务 ID
            var taskName = $"task_{jobId}";
            var triggerKey = new TriggerKey($"{taskName}_trigger", "weijing_tasks");

            var unscheduled = await _scheduler.UnscheduleJob(triggerKey);

            if (!unscheduled)
            {
                // 尝试直接用 jobId 作为 JobName
                triggerKey = new TriggerKey($"{jobId}_trigger", "weijing_tasks");
                unscheduled = await _scheduler.UnscheduleJob(triggerKey);
            }

            // 从缓存移除
            _scheduledTasks.TryRemove(jobId, out _);

            _logger?.LogInformation("任务已移除: JobId={JobId}, Success={Success}", jobId, unscheduled);
        }

        /// <inheritdoc/>
        public async Task RescheduleTaskAsync(ScheduleTask task)
        {
            if (task == null) throw new ArgumentNullException(nameof(task));

            // 先移除旧任务
            await UnscheduleTaskAsync(task.Id);

            // 重新注册
            await ScheduleTaskAsync(task);

            _logger?.LogInformation("任务已重新调度: Name={Name}", task.Name);
        }

        /// <inheritdoc/>
        public Task<List<ScheduleTask>> GetAllScheduledTasksAsync()
        {
            return Task.FromResult(_scheduledTasks.Values.ToList());
        }

        /// <summary>
        /// 触发任务执行完成事件（供 TaskJob 调用）。
        /// </summary>
        /// <param name="taskId">任务 ID。</param>
        /// <param name="taskName">任务名称。</param>
        /// <param name="success">是否成功。</param>
        /// <param name="errorMessage">错误信息。</param>
        internal void RaiseTaskExecuted(string taskId, string taskName, bool success, string? errorMessage)
        {
            try
            {
                OnTaskExecuted?.Invoke(this, new TaskExecutedEventArgs(taskId, taskName, success, errorMessage));
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "触发 OnTaskExecuted 事件异常");
            }
        }

        /// <summary>
        /// 注册节假日日历到 Quartz 调度器。
        /// </summary>
        private async Task RegisterHolidayCalendarsAsync()
        {
            if (_scheduler == null) return;

            var currentYear = DateTime.UtcNow.Year;
            var nextYear = currentYear + 1;

            // 注册当前年和下一年的节假日日历
            await RegisterYearCalendarAsync(currentYear);
            await RegisterYearCalendarAsync(nextYear);
        }

        /// <summary>
        /// 注册单年节假日日历。
        /// </summary>
        /// <param name="year">年份。</param>
        private async Task RegisterYearCalendarAsync(int year)
        {
            if (_scheduler == null) return;

            var calendarName = $"holiday_{year}";

            if (_scheduler.GetCalendar(calendarName) != null)
            {
                return; // 已注册
            }

            var holidayCalendar = await _holidayProvider.GetHolidayCalendarAsync(year);

            await _scheduler.AddCalendar(calendarName, holidayCalendar, replace: true, updateTriggers: true);

            _logger?.LogDebug("已注册节假日日历: {CalendarName}", calendarName);
        }

        /// <summary>
        /// 将 ScheduleTaskEntity 转换为 ScheduleTask 模型。
        /// </summary>
        /// <param name="entity">数据库实体。</param>
        /// <returns>任务模型。</returns>
        private static ScheduleTask ConvertEntityToTask(ScheduleTaskEntity entity)
        {
            var task = new ScheduleTask
            {
                Id = entity.Id,
                Name = entity.Name,
                TriggerTime = entity.TriggerTime,
                Enabled = entity.Enabled,
                Creator = entity.Creator,
                RepeatRule = entity.RepeatRule,
                QuartzJobName = entity.QuartzJobName,
                QuartzJobGroup = entity.QuartzJobGroup,
                Actions = new List<TaskAction>()
            };

            // 解析触发类型
            if (Enum.TryParse<TriggerType>(entity.TriggerType, true, out var triggerType))
            {
                task.TriggerType = triggerType;
            }

            // 解析 Weekdays JSON
            if (!string.IsNullOrEmpty(entity.WeekdaysJson))
            {
                try
                {
                    task.Weekdays = JsonConvert.DeserializeObject<int[]>(entity.WeekdaysJson)
                        ?? Array.Empty<int>();
                }
                catch
                {
                    task.Weekdays = Array.Empty<int>();
                }
            }

            // 解析节假日模式
            if (Enum.TryParse<HolidayMode>(entity.HolidayMode, true, out var holidayMode))
            {
                task.HolidayMode = holidayMode;
            }

            // 解析创建时间
            if (DateTime.TryParse(entity.CreatedAt, out var createdAt))
            {
                task.CreatedAt = createdAt;
            }

            return task;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_isRunning)
            {
                _ = StopAsync();
            }

            // IScheduler 不实现 IDisposable，通过 Shutdown 释放
            if (_scheduler != null && !_scheduler.IsShutdown)
            {
                _scheduler.Shutdown().Wait();
            }
            _logger?.LogInformation("QuartzTaskScheduler 已释放");
        }
    }
}
