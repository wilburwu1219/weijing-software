using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Quartz;
using WeijingControl.Core.Dpt;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models;
using WeijingControl.Core.Storage.SQLite.Repositories;

namespace WeijingControl.Core.Scheduling
{
    /// <summary>
    /// Quartz IJob 实现 — 执行定时任务的设备控制动作。
    /// 从 JobDataMap 获取任务信息和动作列表，按 SortOrder 顺序执行每个动作。
    /// 通过 IServiceProvider 解析依赖服务（IGatewayManager, IDptProcessor, IDevicePointRepository）。
    /// </summary>
    public class TaskJob : IJob
    {
        /// <summary>
        /// JobDataMap 键常量。
        /// </summary>
        public static readonly string KeyTaskId = "taskId";
        public static readonly string KeyTaskName = "taskName";
        public static readonly string KeyActionsJson = "actionsJson";
        public static readonly string KeyServiceProvider = "serviceProvider";

        /// <summary>
        /// 执行定时任务。
        /// </summary>
        /// <param name="context">Quartz 执行上下文。</param>
        /// <returns>执行任务。</returns>
        public async Task Execute(IJobExecutionContext context)
        {
            var dataMap = context.MergedJobDataMap;
            var taskId = dataMap.GetString(KeyTaskId) ?? string.Empty;
            var taskName = dataMap.GetString(KeyTaskName) ?? string.Empty;
            var actionsJson = dataMap.GetString(KeyActionsJson) ?? "[]";

            var logger = ResolveService<ILogger<TaskJob>>(context);
            logger?.LogInformation("开始执行定时任务: Id={TaskId}, Name={TaskName}", taskId, taskName);

            bool success = true;
            string? errorMessage = null;

            try
            {
                // 反序列化动作列表
                var actions = JsonConvert.DeserializeObject<TaskAction[]>(actionsJson)
                    ?? Array.Empty<TaskAction>();

                var gatewayManager = ResolveService<IGatewayManager>(context);
                var dptProcessor = ResolveService<IDptProcessor>(context);
                var pointRepository = ResolveService<IDevicePointRepository>(context);

                if (gatewayManager == null || dptProcessor == null || pointRepository == null)
                {
                    throw new InvalidOperationException("无法解析必要的服务依赖");
                }

                // 按 SortOrder 排序后执行
                var sortedActions = actions.OrderBy(a => a.SortOrder).ToList();

                foreach (var action in sortedActions)
                {
                    try
                    {
                        // 查找设备点位以获取 GroupAddress 和 DptType
                        var pointEntity = await pointRepository.GetByIdAsync(action.PointId);
                        if (pointEntity == null)
                        {
                            logger?.LogWarning("动作跳过：设备点位不存在 PointId={PointId}", action.PointId);
                            continue;
                        }

                        var groupAddress = !string.IsNullOrEmpty(pointEntity.StatusAddress)
                            ? pointEntity.StatusAddress
                            : pointEntity.ControlAddress;

                        if (string.IsNullOrEmpty(groupAddress))
                        {
                            logger?.LogWarning("动作跳过：组地址为空 PointId={PointId}", action.PointId);
                            continue;
                        }

                        var dptType = pointEntity.DptType;

                        // DPT 编码
                        var encodedData = dptProcessor.Encode(action.TargetValue, dptType);

                        // 写入 KNX 总线
                        var writeSuccess = await gatewayManager.WriteGroupValueAsync(groupAddress, encodedData);

                        if (writeSuccess)
                        {
                            logger?.LogInformation("动作执行成功: Point={Point}, GA={Ga}, Value={Value}",
                                action.PointName, groupAddress, action.TargetValue);
                        }
                        else
                        {
                            logger?.LogWarning("动作执行失败: Point={Point}, GA={Ga}", action.PointName, groupAddress);
                            success = false;
                        }
                    }
                    catch (Exception ex)
                    {
                        logger?.LogError(ex, "动作执行异常: Point={Point}", action.PointName);
                        success = false;
                        // 不中断后续动作
                    }
                }

                logger?.LogInformation("定时任务执行完成: Name={TaskName}, Success={Success}", taskName, success);
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "定时任务执行异常: Id={TaskId}, Name={TaskName}", taskId, taskName);
                success = false;
                errorMessage = ex.Message;
            }

            // 触发事件通知
            var scheduler = ResolveService<ITaskScheduler>(context);
            if (scheduler is QuartzTaskScheduler quartzScheduler)
            {
                quartzScheduler.RaiseTaskExecuted(taskId, taskName, success, errorMessage);
            }

            // 如果失败，设置 refire 标志（可选）
            if (!success && context.RefireCount < 1)
            {
                context.JobDetail.JobDataMap.Put("_executionError", errorMessage ?? "Unknown error");
            }
        }

        /// <summary>
        /// 从 JobDataMap 中的 IServiceProvider 解析服务。
        /// </summary>
        /// <typeparam name="T">服务类型。</typeparam>
        /// <param name="context">Quartz 上下文。</param>
        /// <returns>服务实例；解析失败返回 null。</returns>
        private static T? ResolveService<T>(IJobExecutionContext context) where T : class
        {
            try
            {
                var dataMap = context.MergedJobDataMap;
                var sp = dataMap.Get(KeyServiceProvider) as IServiceProvider;
                if (sp == null) return null;

                return sp.GetService(typeof(T)) as T;
            }
            catch
            {
                return null;
            }
        }
    }
}
