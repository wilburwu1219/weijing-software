using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quartz;
using WeijingControl.Core.Services;

namespace WeijingControl.Core.Scheduling
{
    /// <summary>
    /// Quartz IJob 实现 — 触发场景执行。
    /// 从 JobDataMap 获取 SceneId，通过 ISceneEngine 执行场景的所有动作。
    /// 支持场景间延迟和执行排序。
    /// </summary>
    public class SceneJob : IJob
    {
        /// <summary>
        /// JobDataMap 键常量。
        /// </summary>
        public static readonly string KeySceneId = "sceneId";
        public static readonly string KeySceneName = "sceneName";
        public static readonly string KeyServiceProvider = "serviceProvider";

        /// <summary>
        /// 执行场景触发。
        /// </summary>
        /// <param name="context">Quartz 执行上下文。</param>
        /// <returns>执行任务。</returns>
        public async Task Execute(IJobExecutionContext context)
        {
            var dataMap = context.MergedJobDataMap;
            var sceneId = dataMap.GetString(KeySceneId) ?? string.Empty;
            var sceneName = dataMap.GetString(KeySceneName) ?? string.Empty;

            var logger = ResolveService<ILogger<SceneJob>>(context);
            logger?.LogInformation("开始执行定时场景: Id={SceneId}, Name={SceneName}", sceneId, sceneName);

            try
            {
                var sceneEngine = ResolveService<ISceneEngine>(context);
                if (sceneEngine == null)
                {
                    throw new InvalidOperationException("无法解析 ISceneEngine 服务");
                }

                var result = await sceneEngine.ExecuteSceneAsync(sceneId);

                logger?.LogInformation("定时场景执行完成: Name={SceneName}, Result={Result}",
                    sceneName, result);
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "定时场景执行异常: Id={SceneId}, Name={SceneName}", sceneId, sceneName);
                // 场景执行失败不中断调度器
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
