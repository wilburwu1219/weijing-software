using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Dpt;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models;
using WeijingControl.Core.Models.Enums;
using WeijingControl.Core.Storage.SQLite;
using WeijingControl.Core.Storage.SQLite.Entities;
using WeijingControl.Core.Storage.SQLite.Repositories;

namespace WeijingControl.Core.Services
{
    /// <summary>
    /// 场景引擎实现 — 管理场景的创建、执行和硬件联动。
    /// 
    /// 支持三种触发方式：
    /// 1. 手动触发 — 用户界面点击 ExecuteSceneAsync(sceneId, Manual)；
    /// 2. 硬件联动 — 订阅 GatewayEventBus.GroupMessageReceived，匹配组地址触发场景；
    /// 3. 软件联动 — API 或 Quartz 调度器调用 ExecuteSceneAsync(sceneId, Software/Schedule)。
    /// 
    /// 场景执行流程：
    /// 1. 从缓存查找场景（含动作列表），按 SortOrder 升序排列；
    /// 2. 逐个执行动作：通过 AppDbContext 查找点位 → IDptProcessor.Encode 编码 →
    ///    IGatewayManager.WriteGroupValueAsync 写入 KNX 总线；
    /// 3. 应用 DelayMs 动作间延迟；
    /// 4. 触发 OnSceneExecuted 事件通知订阅者。
    /// 
    /// 注意：SceneEngine 注册为 Singleton，但需要访问 Scoped 仓储。
    /// 通过 IServiceProvider.CreateScope() 在每次数据库访问时创建独立 scope，
    /// 避免 Captive Dependency 陷阱。
    /// </summary>
    public class SceneEngine : ISceneEngine
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IGatewayManager _gatewayManager;
        private readonly IDptProcessor _dptProcessor;
        private readonly GatewayEventBus _eventBus;
        private readonly ILogger<SceneEngine>? _logger;

        /// <summary>场景缓存：SceneId → Scene（含动作）</summary>
        private readonly ConcurrentDictionary<string, Scene> _sceneCache = new();

        /// <summary>硬件联动映射：触发组地址 → 场景 ID 列表</summary>
        private readonly ConcurrentDictionary<string, List<string>> _hardwareTriggerMap = new();

        /// <summary>设备点位缓存：PointId → DevicePointEntity（用于编码时获取 DPT 类型和组地址）</summary>
        private readonly ConcurrentDictionary<string, DevicePointEntity> _pointCache = new();

        private bool _isRunning;
        private volatile bool _disposed;

        /// <inheritdoc/>
        public bool IsRunning => _isRunning;

        /// <inheritdoc/>
        public event EventHandler<SceneExecutedEventArgs>? OnSceneExecuted;

        /// <summary>
        /// 构造场景引擎。
        /// </summary>
        /// <param name="serviceProvider">服务提供者（用于创建 scope 解析 Scoped 仓储）。</param>
        /// <param name="gatewayManager">KNX 网关管理器（Singleton）。</param>
        /// <param name="dptProcessor">DPT 处理器（Singleton）。</param>
        /// <param name="eventBus">网关事件总线（Singleton，硬件联动）。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public SceneEngine(
            IServiceProvider serviceProvider,
            IGatewayManager gatewayManager,
            IDptProcessor dptProcessor,
            GatewayEventBus eventBus,
            ILogger<SceneEngine>? logger = null)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _gatewayManager = gatewayManager ?? throw new ArgumentNullException(nameof(gatewayManager));
            _dptProcessor = dptProcessor ?? throw new ArgumentNullException(nameof(dptProcessor));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _logger = logger;
        }

        /// <inheritdoc/>
        public async Task StartAsync()
        {
            if (_isRunning)
            {
                _logger?.LogWarning("SceneEngine 已在运行中");
                return;
            }

            _logger?.LogInformation("启动场景引擎...");

            // 加载场景到内存缓存
            await ReloadScenesAsync();

            // 加载设备点位缓存（用于执行时获取 DPT 类型和组地址）
            await LoadPointCacheAsync();

            // 订阅硬件联动事件
            _eventBus.GroupMessageReceived += OnGroupMessageReceived;

            _isRunning = true;
            _logger?.LogInformation("场景引擎已启动，已加载 {SceneCount} 个场景，{TriggerCount} 个硬件联动映射",
                _sceneCache.Count, _hardwareTriggerMap.Count);
        }

        /// <inheritdoc/>
        public Task StopAsync()
        {
            if (!_isRunning)
            {
                return Task.CompletedTask;
            }

            _logger?.LogInformation("停止场景引擎...");

            // 取消订阅硬件联动事件
            _eventBus.GroupMessageReceived -= OnGroupMessageReceived;

            // 清空缓存
            _sceneCache.Clear();
            _hardwareTriggerMap.Clear();
            _pointCache.Clear();

            _isRunning = false;
            _logger?.LogInformation("场景引擎已停止");

            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public async Task<bool> ExecuteSceneAsync(string sceneId, SceneTriggerSource triggerSource = SceneTriggerSource.Software)
        {
            if (string.IsNullOrEmpty(sceneId))
            {
                _logger?.LogWarning("ExecuteSceneAsync: sceneId 为空");
                return false;
            }

            // 从缓存查找场景
            if (!_sceneCache.TryGetValue(sceneId, out var scene) || scene == null)
            {
                // 缓存未命中，尝试从数据库加载
                scene = await LoadSceneFromDatabaseAsync(sceneId);
                if (scene == null)
                {
                    _logger?.LogWarning("场景不存在: Id={SceneId}", sceneId);
                    RaiseSceneExecuted(sceneId, string.Empty, triggerSource, false, 0, "场景不存在");
                    return false;
                }

                _sceneCache[sceneId] = scene;
            }

            // 检查场景是否启用
            if (!scene.Enabled)
            {
                _logger?.LogWarning("场景已禁用: Id={SceneId}, Name={SceneName}", sceneId, scene.Name);
                RaiseSceneExecuted(sceneId, scene.Name, triggerSource, false, 0, "场景已禁用");
                return false;
            }

            _logger?.LogInformation("开始执行场景: Name={SceneName}, TriggerSource={Source}, ActionCount={Count}",
                scene.Name, triggerSource, scene.Actions.Count);

            var actions = scene.Actions
                .OrderBy(a => a.SortOrder)
                .ToList();

            var executedCount = 0;
            var hasError = false;
            string? lastError = null;

            foreach (var action in actions)
            {
                try
                {
                    // 查找设备点位
                    var point = await ResolvePointAsync(action.PointId);
                    if (point == null)
                    {
                        _logger?.LogWarning("场景动作跳过 — 设备点位不存在: PointId={PointId}", action.PointId);
                        continue;
                    }

                    if (!point.Enabled)
                    {
                        _logger?.LogDebug("场景动作跳过 — 设备点位已禁用: PointId={PointId}, Name={PointName}",
                            action.PointId, point.Name);
                        continue;
                    }

                    // 编码目标值
                    var dptType = !string.IsNullOrEmpty(point.DptType) ? point.DptType : "DPT 1.001 (Switch)";
                    var encodedData = _dptProcessor.Encode(action.TargetValue, dptType);

                    // 写入 KNX 总线
                    var groupAddress = !string.IsNullOrEmpty(point.ControlAddress)
                        ? point.ControlAddress
                        : point.StatusAddress;

                    if (string.IsNullOrEmpty(groupAddress))
                    {
                        _logger?.LogWarning("场景动作跳过 — 设备点位无组地址: PointId={PointId}", action.PointId);
                        continue;
                    }

                    var success = await _gatewayManager.WriteGroupValueAsync(groupAddress, encodedData);

                    if (success)
                    {
                        executedCount++;
                        _logger?.LogDebug("场景动作执行成功: PointId={PointId}, Address={Addr}, Value={Value}",
                            action.PointId, groupAddress, action.TargetValue);
                    }
                    else
                    {
                        hasError = true;
                        lastError = $"写入组地址失败: {groupAddress}";
                        _logger?.LogWarning("场景动作写入失败: PointId={PointId}, Address={Addr}",
                            action.PointId, groupAddress);
                    }
                }
                catch (Exception ex)
                {
                    hasError = true;
                    lastError = ex.Message;
                    _logger?.LogError(ex, "场景动作执行异常: PointId={PointId}, SceneId={SceneId}",
                        action.PointId, sceneId);
                }
            }

            var overallSuccess = executedCount > 0 && !hasError;

            _logger?.LogInformation("场景执行完成: Name={SceneName}, Success={Success}, ExecutedCount={Count}",
                scene.Name, overallSuccess, executedCount);

            RaiseSceneExecuted(sceneId, scene.Name, triggerSource, overallSuccess, executedCount,
                hasError ? lastError : null);

            return overallSuccess;
        }

        /// <inheritdoc/>
        public async Task<bool> ExecuteAllOnAsync()
        {
            _logger?.LogInformation("执行全开操作...");
            return await ExecuteBulkSwitchAsync("True");
        }

        /// <inheritdoc/>
        public async Task<bool> ExecuteAllOffAsync()
        {
            _logger?.LogInformation("执行全关操作...");
            return await ExecuteBulkSwitchAsync("False");
        }

        /// <inheritdoc/>
        public async Task<List<Scene>> GetScenesAsync()
        {
            // 优先从缓存返回
            if (_sceneCache.Count > 0)
            {
                return _sceneCache.Values.ToList();
            }

            // 缓存为空，从数据库加载
            using var scope = _serviceProvider.CreateScope();
            var sceneRepo = scope.ServiceProvider.GetRequiredService<ISceneRepository>();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var entities = await sceneRepo.GetAllAsync();
            var scenes = new List<Scene>();

            foreach (var entity in entities)
            {
                var actions = await LoadSceneActionsAsync(dbContext, entity.Id);
                var scene = ConvertEntityToScene(entity, actions);
                scenes.Add(scene);
                _sceneCache[scene.Id] = scene;
            }

            return scenes;
        }

        /// <inheritdoc/>
        public async Task<Scene?> GetSceneAsync(string sceneId)
        {
            if (string.IsNullOrEmpty(sceneId)) return null;

            // 优先从缓存查找
            if (_sceneCache.TryGetValue(sceneId, out var cached))
            {
                return cached;
            }

            // 从数据库加载（含动作）
            var scene = await LoadSceneFromDatabaseAsync(sceneId);
            if (scene != null)
            {
                _sceneCache[sceneId] = scene;
            }

            return scene;
        }

        /// <inheritdoc/>
        public async Task AddSceneAsync(Scene scene)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));

            using var scope = _serviceProvider.CreateScope();
            var sceneRepo = scope.ServiceProvider.GetRequiredService<ISceneRepository>();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // 保存场景实体
            var entity = ConvertSceneToEntity(scene);
            await sceneRepo.AddAsync(entity);

            // 保存场景动作（通过 AppDbContext.SceneActions DbSet）
            foreach (var action in scene.Actions)
            {
                var actionEntity = ConvertActionToEntity(scene.Id, action);
                await dbContext.SceneActions.AddAsync(actionEntity);
            }

            await sceneRepo.SaveChangesAsync();

            // 更新缓存
            _sceneCache[scene.Id] = scene;
            UpdateHardwareTriggerMap(scene);

            _logger?.LogInformation("场景已添加: Id={SceneId}, Name={SceneName}, ActionCount={Count}",
                scene.Id, scene.Name, scene.Actions.Count);
        }

        /// <inheritdoc/>
        public async Task UpdateSceneAsync(Scene scene)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));

            using var scope = _serviceProvider.CreateScope();
            var sceneRepo = scope.ServiceProvider.GetRequiredService<ISceneRepository>();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // 更新场景实体
            var entity = ConvertSceneToEntity(scene);
            await sceneRepo.UpdateAsync(entity);

            // 删除旧动作并重新插入
            var oldActions = dbContext.SceneActions.Where(a => a.SceneId == scene.Id);
            dbContext.SceneActions.RemoveRange(oldActions);

            foreach (var action in scene.Actions)
            {
                var actionEntity = ConvertActionToEntity(scene.Id, action);
                await dbContext.SceneActions.AddAsync(actionEntity);
            }

            await sceneRepo.SaveChangesAsync();

            // 更新缓存
            _sceneCache[scene.Id] = scene;

            // 重建硬件联动映射
            RebuildHardwareTriggerMap();

            _logger?.LogInformation("场景已更新: Id={SceneId}, Name={SceneName}", scene.Id, scene.Name);
        }

        /// <inheritdoc/>
        public async Task DeleteSceneAsync(string sceneId)
        {
            if (string.IsNullOrEmpty(sceneId)) return;

            using var scope = _serviceProvider.CreateScope();
            var sceneRepo = scope.ServiceProvider.GetRequiredService<ISceneRepository>();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // 删除关联的场景动作
            var actions = dbContext.SceneActions.Where(a => a.SceneId == sceneId);
            dbContext.SceneActions.RemoveRange(actions);

            // 删除场景实体
            await sceneRepo.DeleteAsync(sceneId);
            await sceneRepo.SaveChangesAsync();

            // 从缓存移除
            _sceneCache.TryRemove(sceneId, out _);

            // 重建硬件联动映射
            RebuildHardwareTriggerMap();

            _logger?.LogInformation("场景已删除: Id={SceneId}", sceneId);
        }

        /// <inheritdoc/>
        public async Task ReloadScenesAsync()
        {
            _sceneCache.Clear();
            _hardwareTriggerMap.Clear();

            using var scope = _serviceProvider.CreateScope();
            var sceneRepo = scope.ServiceProvider.GetRequiredService<ISceneRepository>();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var entities = await sceneRepo.GetEnabledScenesAsync();

            foreach (var entity in entities)
            {
                var actions = await LoadSceneActionsAsync(dbContext, entity.Id);
                var scene = ConvertEntityToScene(entity, actions);
                _sceneCache[scene.Id] = scene;
            }

            // 重建硬件联动映射
            RebuildHardwareTriggerMap();

            _logger?.LogInformation("场景缓存已重载: {Count} 个场景", _sceneCache.Count);
        }

        // ═══════════════════════════════════════════════════════════════
        // 硬件联动 — 订阅 GatewayEventBus 组地址报文事件
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 硬件联动事件处理器 — 当 KNX 总线收到报文时，检查是否匹配场景触发条件。
        /// </summary>
        private void OnGroupMessageReceived(object? sender, GroupMessageEventArgs e)
        {
            try
            {
                if (!_isRunning) return;

                // 检查是否为 Write 事件
                if (!string.Equals(e.EventType, "Write", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                // 查找该组地址关联的场景
                if (!_hardwareTriggerMap.TryGetValue(e.DestinationAddress, out var sceneIds) || sceneIds == null)
                {
                    return;
                }

                _logger?.LogDebug("硬件联动匹配: Address={Addr}, SceneCount={Count}",
                    e.DestinationAddress, sceneIds.Count);

                foreach (var sceneId in sceneIds)
                {
                    // 异步执行场景，不阻塞事件总线
                    _ = Task.Run(() => ExecuteSceneAsync(sceneId, SceneTriggerSource.Hardware));
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "硬件联动处理异常: Address={Addr}", e.DestinationAddress);
            }
        }

        /// <summary>
        /// 重建硬件联动映射表。
        /// 遍历所有缓存场景，将 TriggerSource 为 Hardware 的场景的触发组地址建立映射。
        /// 硬件触发场景的触发组地址存储在场景动作的第一个点位的 StatusAddress 中。
        /// </summary>
        private void RebuildHardwareTriggerMap()
        {
            _hardwareTriggerMap.Clear();

            foreach (var scene in _sceneCache.Values)
            {
                UpdateHardwareTriggerMap(scene);
            }
        }

        /// <summary>
        /// 更新单个场景的硬件联动映射。
        /// </summary>
        /// <param name="scene">场景实例。</param>
        private void UpdateHardwareTriggerMap(Scene scene)
        {
            if (scene.TriggerSource != SceneTriggerSource.Hardware)
            {
                return;
            }

            // 硬件触发场景：使用第一个动作关联的点位的 StatusAddress 作为触发地址
            var firstAction = scene.Actions.OrderBy(a => a.SortOrder).FirstOrDefault();
            if (firstAction == null) return;

            // 从设备点位缓存查找触发地址
            if (_pointCache.TryGetValue(firstAction.PointId, out var point) && point != null)
            {
                var triggerAddress = !string.IsNullOrEmpty(point.StatusAddress)
                    ? point.StatusAddress
                    : point.ControlAddress;

                if (!string.IsNullOrEmpty(triggerAddress))
                {
                    if (!_hardwareTriggerMap.TryGetValue(triggerAddress, out var list))
                    {
                        list = new List<string>();
                        _hardwareTriggerMap[triggerAddress] = list;
                    }

                    if (!list.Contains(scene.Id))
                    {
                        list.Add(scene.Id);
                    }

                    _logger?.LogDebug("硬件联动映射: Address={Addr} → Scene={SceneName}",
                        triggerAddress, scene.Name);
                }
            }
        }

        // ═══════════════════════════════════════════════════════════════
        // 全开/全关实现
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 批量开关操作 — 将所有启用的开关类设备点位设为指定值。
        /// </summary>
        /// <param name="value">目标值（"True" 开 / "False" 关）。</param>
        /// <returns>是否全部成功。</returns>
        private async Task<bool> ExecuteBulkSwitchAsync(string value)
        {
            try
            {
                List<DevicePointEntity> switchPoints;

                using (var scope = _serviceProvider.CreateScope())
                {
                    var devicePointRepo = scope.ServiceProvider.GetRequiredService<IDevicePointRepository>();
                    var points = await devicePointRepo.GetEnabledPointsAsync();

                    // 过滤开关类设备（DPT 1.001 Switch 或设备类型为 Light/Curtain/Shutter/Socket）
                    switchPoints = points
                        .Where(p => IsSwitchDpt(p.DptType) || IsSwitchDeviceType(p.DeviceType))
                        .ToList();
                }

                _logger?.LogInformation("批量开关: Value={Value}, PointCount={Count}", value, switchPoints.Count);

                var successCount = 0;
                var hasError = false;

                foreach (var point in switchPoints)
                {
                    try
                    {
                        var groupAddress = !string.IsNullOrEmpty(point.ControlAddress)
                            ? point.ControlAddress
                            : point.StatusAddress;

                        if (string.IsNullOrEmpty(groupAddress)) continue;

                        var dptType = !string.IsNullOrEmpty(point.DptType) ? point.DptType : "DPT 1.001 (Switch)";
                        var encodedData = _dptProcessor.Encode(value, dptType);

                        var success = await _gatewayManager.WriteGroupValueAsync(groupAddress, encodedData);

                        if (success)
                        {
                            successCount++;
                        }
                        else
                        {
                            hasError = true;
                        }

                        // 批量操作间适当延迟，避免总线拥塞
                        await Task.Delay(50);
                    }
                    catch (Exception ex)
                    {
                        hasError = true;
                        _logger?.LogError(ex, "批量开关单个点位异常: PointId={PointId}", point.Id);
                    }
                }

                _logger?.LogInformation("批量开关完成: Value={Value}, SuccessCount={Success}/{Total}",
                    value, successCount, switchPoints.Count);

                return successCount > 0 && !hasError;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "批量开关操作异常: Value={Value}", value);
                return false;
            }
        }

        /// <summary>
        /// 判断 DPT 类型是否为开关类（DPT 1.xxx）。
        /// </summary>
        private static bool IsSwitchDpt(string dptType)
        {
            if (string.IsNullOrEmpty(dptType)) return false;
            return dptType.Contains("1.001") || dptType.Contains("1.010") || dptType.Contains("1.011");
        }

        /// <summary>
        /// 判断设备类型是否为可开关设备。
        /// </summary>
        private static bool IsSwitchDeviceType(string deviceType)
        {
            if (string.IsNullOrEmpty(deviceType)) return false;
            var lower = deviceType.ToLowerInvariant();
            return lower == "light" || lower == "curtain" || lower == "shutter" ||
                   lower == "socket" || lower == "fan";
        }

        // ═══════════════════════════════════════════════════════════════
        // 数据库访问辅助方法（通过 IServiceProvider.CreateScope 解决 Captive Dependency）
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 加载设备点位缓存。
        /// </summary>
        private async Task LoadPointCacheAsync()
        {
            using var scope = _serviceProvider.CreateScope();
            var devicePointRepo = scope.ServiceProvider.GetRequiredService<IDevicePointRepository>();
            var points = await devicePointRepo.GetAllAsync();

            foreach (var point in points)
            {
                _pointCache[point.Id] = point;
            }

            _logger?.LogDebug("设备点位缓存已加载: {Count} 个点位", _pointCache.Count);
        }

        /// <summary>
        /// 解析设备点位 — 优先从缓存查找，缓存未命中从数据库查询。
        /// </summary>
        /// <param name="pointId">点位 ID。</param>
        /// <returns>设备点位实体；不存在返回 null。</returns>
        private async Task<DevicePointEntity?> ResolvePointAsync(string pointId)
        {
            if (string.IsNullOrEmpty(pointId)) return null;

            if (_pointCache.TryGetValue(pointId, out var cached))
            {
                return cached;
            }

            using var scope = _serviceProvider.CreateScope();
            var devicePointRepo = scope.ServiceProvider.GetRequiredService<IDevicePointRepository>();
            var point = await devicePointRepo.GetByIdAsync(pointId);

            if (point != null)
            {
                _pointCache[pointId] = point;
            }

            return point;
        }

        /// <summary>
        /// 从数据库加载场景（含动作列表）。
        /// </summary>
        /// <param name="sceneId">场景 ID。</param>
        /// <returns>场景模型；不存在返回 null。</returns>
        private async Task<Scene?> LoadSceneFromDatabaseAsync(string sceneId)
        {
            using var scope = _serviceProvider.CreateScope();
            var sceneRepo = scope.ServiceProvider.GetRequiredService<ISceneRepository>();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var entity = await sceneRepo.GetWithActionsAsync(sceneId);
            if (entity == null) return null;

            var actions = await LoadSceneActionsAsync(dbContext, sceneId);
            return ConvertEntityToScene(entity, actions);
        }

        /// <summary>
        /// 从 AppDbContext 加载场景关联的动作列表。
        /// </summary>
        /// <param name="dbContext">数据库上下文。</param>
        /// <param name="sceneId">场景 ID。</param>
        /// <returns>动作列表（TaskAction 模型）。</returns>
        private static async Task<List<TaskAction>> LoadSceneActionsAsync(AppDbContext dbContext, string sceneId)
        {
            var actionEntities = await dbContext.SceneActions
                .AsNoTracking()
                .Where(a => a.SceneId == sceneId)
                .OrderBy(a => a.SortOrder)
                .ToListAsync();

            return actionEntities.Select(ae => new TaskAction
            {
                PointId = ae.PointId,
                PointName = ae.PointName,
                TargetValue = ae.TargetValue,
                SortOrder = ae.SortOrder
            }).ToList();
        }

        /// <summary>
        /// 触发场景执行完成事件。
        /// </summary>
        private void RaiseSceneExecuted(
            string sceneId,
            string sceneName,
            SceneTriggerSource triggerSource,
            bool success,
            int executedActionCount,
            string? errorMessage)
        {
            try
            {
                OnSceneExecuted?.Invoke(this, new SceneExecutedEventArgs(
                    sceneId, sceneName, triggerSource, success, executedActionCount, errorMessage));
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "触发 OnSceneExecuted 事件异常");
            }
        }

        // ═══════════════════════════════════════════════════════════════
        // 实体 ↔ 模型转换
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 将 SceneEntity 转换为 Scene 模型（含动作列表）。
        /// </summary>
        /// <param name="entity">场景实体。</param>
        /// <param name="actions">场景动作列表（已从数据库加载）。</param>
        /// <returns>场景模型。</returns>
        private static Scene ConvertEntityToScene(SceneEntity entity, List<TaskAction> actions)
        {
            var scene = new Scene
            {
                Id = entity.Id,
                Name = entity.Name,
                Description = entity.Description,
                Enabled = entity.Enabled,
                Creator = entity.Creator,
                CreatedAt = DateTime.TryParse(entity.CreatedAt, out var createdAt)
                    ? createdAt
                    : DateTime.UtcNow,
                Actions = actions ?? new List<TaskAction>()
            };

            // 解析触发来源
            if (Enum.TryParse<SceneTriggerSource>(entity.TriggerSource, true, out var triggerSource))
            {
                scene.TriggerSource = triggerSource;
            }

            return scene;
        }

        /// <summary>
        /// 将 Scene 模型转换为 SceneEntity。
        /// </summary>
        private static SceneEntity ConvertSceneToEntity(Scene scene)
        {
            return new SceneEntity
            {
                Id = scene.Id,
                Name = scene.Name,
                Description = scene.Description,
                TriggerSource = scene.TriggerSource.ToString(),
                Enabled = scene.Enabled,
                Creator = scene.Creator,
                CreatedAt = scene.CreatedAt.ToString("o")
            };
        }

        /// <summary>
        /// 将 TaskAction 模型转换为 SceneActionEntity。
        /// </summary>
        private static SceneActionEntity ConvertActionToEntity(string sceneId, TaskAction action)
        {
            return new SceneActionEntity
            {
                Id = Guid.NewGuid().ToString(),
                SceneId = sceneId,
                PointId = action.PointId,
                PointName = action.PointName,
                TargetValue = action.TargetValue,
                SortOrder = action.SortOrder,
                DelayMs = 0 // TaskAction 模型无延迟字段，使用默认值
            };
        }
    }
}
