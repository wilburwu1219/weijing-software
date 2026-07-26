using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using WeijingControl.Core.Models;
using WeijingControl.Core.Models.Enums;

namespace WeijingControl.Core.Services
{
    /// <summary>
    /// 场景执行完成事件参数。
    /// </summary>
    public class SceneExecutedEventArgs : EventArgs
    {
        /// <summary>场景 ID</summary>
        public string SceneId { get; }

        /// <summary>场景名称</summary>
        public string SceneName { get; }

        /// <summary>触发来源</summary>
        public SceneTriggerSource TriggerSource { get; }

        /// <summary>执行时间（UTC）</summary>
        public DateTime ExecutedAt { get; } = DateTime.UtcNow;

        /// <summary>是否成功</summary>
        public bool Success { get; }

        /// <summary>已执行的动作数量</summary>
        public int ExecutedActionCount { get; }

        /// <summary>错误信息（失败时）</summary>
        public string? ErrorMessage { get; }

        /// <summary>
        /// 构造场景执行事件参数。
        /// </summary>
        /// <param name="sceneId">场景 ID。</param>
        /// <param name="sceneName">场景名称。</param>
        /// <param name="triggerSource">触发来源。</param>
        /// <param name="success">是否成功。</param>
        /// <param name="executedActionCount">已执行的动作数量。</param>
        /// <param name="errorMessage">错误信息。</param>
        public SceneExecutedEventArgs(
            string sceneId,
            string sceneName,
            SceneTriggerSource triggerSource,
            bool success,
            int executedActionCount = 0,
            string? errorMessage = null)
        {
            SceneId = sceneId ?? string.Empty;
            SceneName = sceneName ?? string.Empty;
            TriggerSource = triggerSource;
            Success = success;
            ExecutedActionCount = executedActionCount;
            ErrorMessage = errorMessage;
        }
    }

    /// <summary>
    /// 场景引擎接口 — 管理场景的创建、执行和硬件联动。
    /// 支持三种触发方式：
    /// 1. 手动触发 — 用户界面点击执行；
    /// 2. 硬件联动 — KNX 总线硬件按键触发（订阅 GatewayEventBus）；
    /// 3. 软件联动 — API 或 Quartz 调度器调用。
    /// </summary>
    public interface ISceneEngine
    {
        /// <summary>场景引擎是否正在运行</summary>
        bool IsRunning { get; }

        /// <summary>场景执行完成事件</summary>
        event EventHandler<SceneExecutedEventArgs>? OnSceneExecuted;

        /// <summary>
        /// 启动场景引擎 — 从 SQLite 加载所有启用场景并订阅 GatewayEventBus 硬件联动。
        /// </summary>
        /// <returns>启动任务。</returns>
        Task StartAsync();

        /// <summary>
        /// 停止场景引擎 — 取消事件订阅并清空内存缓存。
        /// </summary>
        /// <returns>停止任务。</returns>
        Task StopAsync();

        /// <summary>
        /// 执行指定场景 — 按动作 SortOrder 顺序编码并写入 KNX 总线。
        /// </summary>
        /// <param name="sceneId">场景 ID。</param>
        /// <param name="triggerSource">触发来源（默认 Software）。</param>
        /// <returns>执行是否成功。</returns>
        Task<bool> ExecuteSceneAsync(string sceneId, SceneTriggerSource triggerSource = SceneTriggerSource.Software);

        /// <summary>
        /// 全开 — 将所有启用的开关类设备点位设为 "On"/"True"。
        /// </summary>
        /// <returns>执行是否成功。</returns>
        Task<bool> ExecuteAllOnAsync();

        /// <summary>
        /// 全关 — 将所有启用的开关类设备点位设为 "Off"/"False"。
        /// </summary>
        /// <returns>执行是否成功。</returns>
        Task<bool> ExecuteAllOffAsync();

        /// <summary>
        /// 获取所有场景列表。
        /// </summary>
        /// <returns>场景列表。</returns>
        Task<List<Scene>> GetScenesAsync();

        /// <summary>
        /// 根据 ID 获取场景（含动作列表）。
        /// </summary>
        /// <param name="sceneId">场景 ID。</param>
        /// <returns>场景实例；不存在返回 null。</returns>
        Task<Scene?> GetSceneAsync(string sceneId);

        /// <summary>
        /// 添加新场景。
        /// </summary>
        /// <param name="scene">场景配置。</param>
        /// <returns>添加任务。</returns>
        Task AddSceneAsync(Scene scene);

        /// <summary>
        /// 更新场景配置。
        /// </summary>
        /// <param name="scene">更新后的场景配置。</param>
        /// <returns>更新任务。</returns>
        Task UpdateSceneAsync(Scene scene);

        /// <summary>
        /// 删除场景。
        /// </summary>
        /// <param name="sceneId">场景 ID。</param>
        /// <returns>删除任务。</returns>
        Task DeleteSceneAsync(string sceneId);

        /// <summary>
        /// 重新加载场景缓存（配置变更后调用）。
        /// </summary>
        /// <returns>重载任务。</returns>
        Task ReloadScenesAsync();
    }
}
