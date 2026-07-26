using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Models;
using WeijingControl.Core.Storage.SQLite.Entities;
using WeijingControl.Core.Storage.SQLite.Repositories;

namespace WeijingControl.Core.Services
{
    /// <summary>
    /// 审计日志服务 — 记录用户操作行为，用于安全审计和合规追溯。
    /// 所有用户登录、设备控制、配置变更等关键操作均通过此服务记录审计日志。
    /// 日志持久化到 SQLite audit_logs 表，通过 IAuditLogRepository 访问。
    /// </summary>
    public class AuditService
    {
        private readonly IAuditLogRepository _auditLogRepository;
        private readonly ILogger<AuditService>? _logger;

        /// <summary>
        /// 构造审计日志服务。
        /// </summary>
        /// <param name="auditLogRepository">审计日志仓储。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public AuditService(
            IAuditLogRepository auditLogRepository,
            ILogger<AuditService>? logger = null)
        {
            _auditLogRepository = auditLogRepository ?? throw new ArgumentNullException(nameof(auditLogRepository));
            _logger = logger;
        }

        /// <summary>
        /// 记录审计日志（通用方法）。
        /// </summary>
        /// <param name="userId">操作用户 ID。</param>
        /// <param name="action">操作类型（如 "login", "control", "config_delete"）。</param>
        /// <param name="target">操作目标（如设备 ID、场景 ID）。</param>
        /// <param name="detail">操作详情。</param>
        /// <param name="ipAddress">客户端 IP 地址。</param>
        /// <returns>记录审计日志任务。</returns>
        public async Task LogAsync(
            string userId,
            string action,
            string target = "",
            string detail = "",
            string ipAddress = "")
        {
            try
            {
                var entity = new AuditLogEntity
                {
                    Id = Guid.NewGuid().ToString(),
                    UserId = userId ?? string.Empty,
                    Action = action ?? string.Empty,
                    Target = target ?? string.Empty,
                    Detail = detail ?? string.Empty,
                    IpAddress = ipAddress ?? string.Empty,
                    CreatedAt = DateTime.UtcNow.ToString("o")
                };

                await _auditLogRepository.AddAsync(entity);
                await _auditLogRepository.SaveChangesAsync();

                _logger?.LogDebug("审计日志已记录: User={User}, Action={Action}, Target={Target}",
                    userId, action, target);
            }
            catch (Exception ex)
            {
                // 审计日志记录失败不应影响业务流程
                _logger?.LogError(ex, "记录审计日志异常: User={User}, Action={Action}", userId, action);
            }
        }

        /// <summary>
        /// 记录登录审计日志。
        /// </summary>
        /// <param name="userId">用户 ID。</param>
        /// <param name="username">用户名。</param>
        /// <param name="success">是否登录成功。</param>
        /// <param name="ipAddress">客户端 IP 地址。</param>
        /// <param name="errorMessage">失败原因（登录失败时）。</param>
        /// <returns>记录任务。</returns>
        public Task LogLoginAsync(string userId, string username, bool success, string ipAddress = "", string? errorMessage = null)
        {
            var detail = success
                ? $"用户 '{username}' 登录成功"
                : $"用户 '{username}' 登录失败: {errorMessage ?? "未知原因"}";

            return LogAsync(
                userId: userId,
                action: success ? "login_success" : "login_failed",
                target: username,
                detail: detail,
                ipAddress: ipAddress);
        }

        /// <summary>
        /// 记录设备控制审计日志。
        /// </summary>
        /// <param name="userId">操作用户 ID。</param>
        /// <param name="deviceId">设备点位 ID。</param>
        /// <param name="deviceName">设备名称。</param>
        /// <param name="action">操作动作（如 "write", "read"）。</param>
        /// <param name="value">写入的值。</param>
        /// <returns>记录任务。</returns>
        public Task LogControlAsync(string userId, string deviceId, string deviceName, string action, string value)
        {
            var detail = $"设备 '{deviceName}'({deviceId}) 执行 {action} 操作，值: {value}";

            return LogAsync(
                userId: userId,
                action: $"control_{action}",
                target: deviceId,
                detail: detail);
        }

        /// <summary>
        /// 记录场景执行审计日志。
        /// </summary>
        /// <param name="userId">操作用户 ID。</param>
        /// <param name="sceneId">场景 ID。</param>
        /// <param name="sceneName">场景名称。</param>
        /// <param name="success">是否执行成功。</param>
        /// <param name="triggerSource">触发来源。</param>
        /// <returns>记录任务。</returns>
        public Task LogSceneAsync(string userId, string sceneId, string sceneName, bool success, string triggerSource = "Manual")
        {
            var detail = success
                ? $"场景 '{sceneName}' 执行成功（触发来源: {triggerSource}）"
                : $"场景 '{sceneName}' 执行失败（触发来源: {triggerSource}）";

            return LogAsync(
                userId: userId,
                action: success ? "scene_execute_success" : "scene_execute_failed",
                target: sceneId,
                detail: detail);
        }

        /// <summary>
        /// 记录配置变更审计日志。
        /// </summary>
        /// <param name="userId">操作用户 ID。</param>
        /// <param name="configType">配置类型（如 "gateway", "device_point", "scene", "user"）。</param>
        /// <param name="operation">操作类型（"create", "update", "delete"）。</param>
        /// <param name="targetId">目标 ID。</param>
        /// <param name="targetName">目标名称。</param>
        /// <returns>记录任务。</returns>
        public Task LogConfigChangeAsync(string userId, string configType, string operation, string targetId, string targetName)
        {
            var detail = $"配置变更: {configType} '{targetName}'({targetId}) 执行 {operation} 操作";

            return LogAsync(
                userId: userId,
                action: $"config_{operation}",
                target: targetId,
                detail: detail);
        }

        /// <summary>
        /// 记录登出审计日志。
        /// </summary>
        /// <param name="userId">用户 ID。</param>
        /// <param name="username">用户名。</param>
        /// <param name="ipAddress">客户端 IP 地址。</param>
        /// <returns>记录任务。</returns>
        public Task LogLogoutAsync(string userId, string username, string ipAddress = "")
        {
            return LogAsync(
                userId: userId,
                action: "logout",
                target: username,
                detail: $"用户 '{username}' 登出",
                ipAddress: ipAddress);
        }

        /// <summary>
        /// 根据用户 ID 获取审计日志列表。
        /// </summary>
        /// <param name="userId">用户 ID。</param>
        /// <returns>审计日志列表（按时间倒序）。</returns>
        public async Task<List<AuditLog>> GetByUserAsync(string userId)
        {
            var entities = await _auditLogRepository.GetByUserAsync(userId);
            return entities.ConvertAll(ConvertEntityToModel);
        }

        /// <summary>
        /// 获取最近的审计日志。
        /// </summary>
        /// <param name="count">获取条数（默认 100）。</param>
        /// <returns>审计日志列表（按时间倒序）。</returns>
        public async Task<List<AuditLog>> GetRecentAsync(int count = 100)
        {
            var entities = await _auditLogRepository.GetRecentAsync(count);
            return entities.ConvertAll(ConvertEntityToModel);
        }

        /// <summary>
        /// 将 AuditLogEntity 转换为 AuditLog 模型。
        /// </summary>
        /// <param name="entity">数据库实体。</param>
        /// <returns>审计日志模型。</returns>
        private static AuditLog ConvertEntityToModel(AuditLogEntity entity)
        {
            return new AuditLog
            {
                Id = entity.Id,
                UserId = entity.UserId,
                Action = entity.Action,
                Target = entity.Target,
                Detail = entity.Detail,
                IpAddress = entity.IpAddress,
                CreatedAt = DateTime.TryParse(entity.CreatedAt, out var createdAt)
                    ? createdAt
                    : DateTime.UtcNow
            };
        }
    }
}
