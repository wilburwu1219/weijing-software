using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WeijingControl.Api.Models;
using WeijingControl.Api.Models.Dto;
using WeijingControl.Core.Models;
using WeijingControl.Core.Models.Enums;
using WeijingControl.Core.Scheduling;
using WeijingControl.Core.Storage.SQLite.Entities;
using WeijingControl.Core.Storage.SQLite.Repositories;

namespace WeijingControl.Api.Controllers
{
    /// <summary>
    /// 任务调度 API — 管理定时任务的创建、更新、删除和执行。
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class TaskController : ControllerBase
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ITaskScheduler _taskScheduler;
        private readonly ILogger<TaskController> _logger;

        public TaskController(
            IServiceProvider serviceProvider,
            ITaskScheduler taskScheduler,
            ILogger<TaskController> logger)
        {
            _serviceProvider = serviceProvider;
            _taskScheduler = taskScheduler;
            _logger = logger;
        }

        /// <summary>获取所有任务</summary>
        [HttpGet]
        public async Task<ApiResponse<List<ScheduleTask>>> GetAll()
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IScheduleTaskRepository>();
            var entities = await repo.GetAllAsync();
            var tasks = entities.Select(ConvertEntityToTask).ToList();
            return ApiResponse<List<ScheduleTask>>.Success(tasks);
        }

        /// <summary>获取任务详情</summary>
        [HttpGet("{id}")]
        public async Task<ApiResponse<ScheduleTask>> GetById(string id)
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IScheduleTaskRepository>();
            var entity = await repo.GetByIdAsync(id);

            if (entity == null)
                return ApiResponse<ScheduleTask>.Error(404, "任务不存在");

            return ApiResponse<ScheduleTask>.Success(ConvertEntityToTask(entity));
        }

        /// <summary>创建任务</summary>
        [HttpPost("create")]
        [Authorize]
        public async Task<ApiResponse<ScheduleTask>> Create([FromBody] TaskCreateRequest request)
        {
            if (string.IsNullOrEmpty(request.Name))
                return ApiResponse<ScheduleTask>.Error(400, "任务名称不能为空");

            var task = new ScheduleTask
            {
                Id = Guid.NewGuid().ToString(),
                Name = request.Name,
                TriggerTime = request.TriggerTime,
                Enabled = request.Enabled,
                Creator = request.Creator,
                CreatedAt = DateTime.UtcNow,
                Actions = request.Actions.Select(a => new TaskAction
                {
                    PointId = a.PointId,
                    PointName = a.PointName,
                    TargetValue = a.TargetValue,
                    SortOrder = a.SortOrder
                }).ToList()
            };

            if (Enum.TryParse<TriggerType>(request.TriggerType, true, out var triggerType))
                task.TriggerType = triggerType;

            if (request.Weekdays != null)
                task.Weekdays = request.Weekdays;

            if (Enum.TryParse<HolidayMode>(request.HolidayMode, true, out var holidayMode))
                task.HolidayMode = holidayMode;

            // 持久化到 SQLite
            using (var scope = _serviceProvider.CreateScope())
            {
                var repo = scope.ServiceProvider.GetRequiredService<IScheduleTaskRepository>();
                var entity = ConvertTaskToEntity(task);
                await repo.AddAsync(entity);

                // 保存任务动作
                var dbContext = scope.ServiceProvider.GetRequiredService<Core.Storage.SQLite.AppDbContext>();
                foreach (var action in task.Actions)
                {
                    await dbContext.TaskActions.AddAsync(new TaskActionEntity
                    {
                        Id = Guid.NewGuid().ToString(),
                        TaskId = task.Id,
                        PointId = action.PointId,
                        PointName = action.PointName,
                        TargetValue = action.TargetValue,
                        SortOrder = action.SortOrder
                    });
                }

                await repo.SaveChangesAsync();
            }

            // 注册到 Quartz 调度器
            await _taskScheduler.ScheduleTaskAsync(task);

            _logger.LogInformation("任务已创建: Id={Id}, Name={Name}", task.Id, task.Name);
            return ApiResponse<ScheduleTask>.Success(task);
        }

        /// <summary>更新任务</summary>
        [HttpPut("update/{id}")]
        [Authorize]
        public async Task<ApiResponse<object>> Update(string id, [FromBody] TaskUpdateRequest request)
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IScheduleTaskRepository>();
            var dbContext = scope.ServiceProvider.GetRequiredService<Core.Storage.SQLite.AppDbContext>();

            var entity = await repo.GetByIdAsync(id);
            if (entity == null)
                return ApiResponse<object>.Error(404, "任务不存在");

            entity.Name = request.Name;
            entity.TriggerTime = request.TriggerTime;
            entity.Enabled = request.Enabled;

            if (Enum.TryParse<TriggerType>(request.TriggerType, true, out var triggerType))
                entity.TriggerType = triggerType.ToString();

            if (request.Weekdays != null)
                entity.WeekdaysJson = Newtonsoft.Json.JsonConvert.SerializeObject(request.Weekdays);

            if (Enum.TryParse<HolidayMode>(request.HolidayMode, true, out var holidayMode))
                entity.HolidayMode = holidayMode.ToString();

            // 删除旧动作并重新插入
            var oldActions = dbContext.TaskActions.Where(a => a.TaskId == id);
            dbContext.TaskActions.RemoveRange(oldActions);

            foreach (var action in request.Actions)
            {
                await dbContext.TaskActions.AddAsync(new TaskActionEntity
                {
                    Id = Guid.NewGuid().ToString(),
                    TaskId = id,
                    PointId = action.PointId,
                    PointName = action.PointName,
                    TargetValue = action.TargetValue,
                    SortOrder = action.SortOrder
                });
            }

            await repo.UpdateAsync(entity);
            await repo.SaveChangesAsync();

            // 重新调度
            var task = ConvertEntityToTask(entity);
            await _taskScheduler.RescheduleTaskAsync(task);

            _logger.LogInformation("任务已更新: Id={Id}", id);
            return ApiResponse<object>.Success(new { id, updated = true });
        }

        /// <summary>删除任务</summary>
        [HttpDelete("delete/{id}")]
        [Authorize]
        public async Task<ApiResponse<object>> Delete(string id)
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IScheduleTaskRepository>();
            var dbContext = scope.ServiceProvider.GetRequiredService<Core.Storage.SQLite.AppDbContext>();

            // 删除关联动作
            var actions = dbContext.TaskActions.Where(a => a.TaskId == id);
            dbContext.TaskActions.RemoveRange(actions);

            await repo.DeleteAsync(id);
            await repo.SaveChangesAsync();

            // 从调度器移除
            await _taskScheduler.UnscheduleTaskAsync(id);

            _logger.LogInformation("任务已删除: Id={Id}", id);
            return ApiResponse<object>.Success(new { id, deleted = true });
        }

        /// <summary>立即执行任务</summary>
        [HttpPost("executeNow/{id}")]
        [Authorize]
        public async Task<ApiResponse<object>> ExecuteNow(string id)
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IScheduleTaskRepository>();
            var entity = await repo.GetByIdAsync(id);

            if (entity == null)
                return ApiResponse<object>.Error(404, "任务不存在");

            var task = ConvertEntityToTask(entity);
            await _taskScheduler.ScheduleTaskAsync(task);

            _logger.LogInformation("任务立即执行: Id={Id}, Name={Name}", id, task.Name);
            return ApiResponse<object>.Success(new { id, executed = true });
        }

        /// <summary>获取已启用的任务</summary>
        [HttpGet("enabled")]
        public async Task<ApiResponse<List<ScheduleTask>>> GetEnabled()
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IScheduleTaskRepository>();
            var allEntities = await repo.GetAllAsync();
            var enabledTasks = allEntities
                .Where(e => e.Enabled)
                .Select(ConvertEntityToTask)
                .ToList();

            return ApiResponse<List<ScheduleTask>>.Success(enabledTasks);
        }

        // ═══════════════════════════════════════════════════════════════
        // 实体转换
        // ═══════════════════════════════════════════════════════════════

        private static ScheduleTask ConvertEntityToTask(ScheduleTaskEntity entity)
        {
            var task = new ScheduleTask
            {
                Id = entity.Id,
                Name = entity.Name,
                TriggerTime = entity.TriggerTime,
                Enabled = entity.Enabled,
                Creator = entity.Creator,
                CreatedAt = DateTime.TryParse(entity.CreatedAt, out var createdAt) ? createdAt : DateTime.UtcNow,
                RepeatRule = entity.RepeatRule,
                QuartzJobName = entity.QuartzJobName,
                QuartzJobGroup = entity.QuartzJobGroup
            };

            if (Enum.TryParse<TriggerType>(entity.TriggerType, true, out var triggerType))
                task.TriggerType = triggerType;

            if (Enum.TryParse<HolidayMode>(entity.HolidayMode, true, out var holidayMode))
                task.HolidayMode = holidayMode;

            if (!string.IsNullOrEmpty(entity.WeekdaysJson))
            {
                try
                {
                    task.Weekdays = Newtonsoft.Json.JsonConvert.DeserializeObject<int[]>(entity.WeekdaysJson) ?? Array.Empty<int>();
                }
                catch { task.Weekdays = Array.Empty<int>(); }
            }

            return task;
        }

        private static ScheduleTaskEntity ConvertTaskToEntity(ScheduleTask task)
        {
            return new ScheduleTaskEntity
            {
                Id = task.Id,
                Name = task.Name,
                TriggerType = task.TriggerType.ToString(),
                TriggerTime = task.TriggerTime,
                WeekdaysJson = task.Weekdays.Length > 0
                    ? Newtonsoft.Json.JsonConvert.SerializeObject(task.Weekdays)
                    : "[]",
                Enabled = task.Enabled,
                HolidayMode = task.HolidayMode.ToString(),
                Creator = task.Creator,
                RepeatRule = task.RepeatRule,
                QuartzJobName = task.QuartzJobName,
                QuartzJobGroup = task.QuartzJobGroup,
                CreatedAt = task.CreatedAt.ToString("o")
            };
        }
    }
}
