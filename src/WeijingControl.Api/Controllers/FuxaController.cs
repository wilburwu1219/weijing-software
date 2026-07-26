using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WeijingControl.Api.Models;
using WeijingControl.Core.Fuxa;
using WeijingControl.Core.Storage.SQLite.Repositories;

namespace WeijingControl.Api.Controllers
{
    /// <summary>
    /// FUXA 管理 API — 提供 FUXA Server 连接状态、Tag 管理、设备点位同步和连接控制功能。
    /// 
    /// 端点：
    /// - GET    /api/fuxa/status      — 获取 FUXA Server 连接状态和服务器信息
    /// - GET    /api/fuxa/tags        — 获取所有 FUXA Tag 列表
    /// - POST   /api/fuxa/syncTags    — 将所有设备点位同步到 FUXA Tag
    /// - POST   /api/fuxa/connect     — 连接 FUXA Server（需认证）
    /// - POST   /api/fuxa/disconnect  — 断开 FUXA Server 连接（需认证）
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class FuxaController : ControllerBase
    {
        private readonly IFuxaConnector _fuxaConnector;
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<FuxaController> _logger;

        /// <summary>
        /// 构造 FUXA 管理控制器。
        /// </summary>
        /// <param name="fuxaConnector">FUXA 连接器（Singleton）。</param>
        /// <param name="serviceProvider">服务提供者（用于解析 Scoped 仓储）。</param>
        /// <param name="logger">日志记录器。</param>
        public FuxaController(
            IFuxaConnector fuxaConnector,
            IServiceProvider serviceProvider,
            ILogger<FuxaController> logger)
        {
            _fuxaConnector = fuxaConnector ?? throw new ArgumentNullException(nameof(fuxaConnector));
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// 获取 FUXA Server 连接状态和服务器信息。
        /// </summary>
        /// <returns>FUXA 服务器状态信息。</returns>
        [HttpGet("status")]
        public async Task<ApiResponse<object>> Status()
        {
            var isConnected = _fuxaConnector.IsConnected;

            FuxaServerInfo? serverInfo = null;
            if (isConnected)
            {
                try
                {
                    serverInfo = await _fuxaConnector.GetServerInfoAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "获取 FUXA 服务器信息失败");
                }
            }

            return ApiResponse<object>.Success(new
            {
                connected = isConnected,
                server = serverInfo != null ? new
                {
                    version = serverInfo.Version,
                    status = serverInfo.Status,
                    tagCount = serverInfo.TagCount,
                    deviceCount = serverInfo.DeviceCount
                } : null
            });
        }

        /// <summary>
        /// 获取所有 FUXA Tag 列表。
        /// </summary>
        /// <returns>FUXA Tag 列表。</returns>
        [HttpGet("tags")]
        public async Task<ApiResponse<List<FuxaTag>>> Tags()
        {
            if (!_fuxaConnector.IsConnected)
            {
                return ApiResponse<List<FuxaTag>>.Error(503, "FUXA Server 未连接");
            }

            try
            {
                var tags = await _fuxaConnector.GetTagsAsync();
                return ApiResponse<List<FuxaTag>>.Success(tags);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "获取 FUXA Tag 列表失败");
                return ApiResponse<List<FuxaTag>>.Error(500, "获取 Tag 列表失败");
            }
        }

        /// <summary>
        /// 将所有设备点位同步到 FUXA Tag。
        /// 遍历数据库中所有启用的设备点位，为每个点位创建或更新对应的 FUXA Tag。
        /// 需要认证。
        /// </summary>
        /// <returns>同步结果（成功数量和总数）。</returns>
        [HttpPost("syncTags")]
        [Authorize]
        public async Task<ApiResponse<object>> SyncTags()
        {
            if (!_fuxaConnector.IsConnected)
            {
                return ApiResponse<object>.Error(503, "FUXA Server 未连接，请先连接");
            }

            // 从数据库获取所有设备点位
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IDevicePointRepository>();

            var entities = await repo.GetAllAsync();

            // 转换为 DevicePoint 模型列表
            var points = new List<Core.Models.DevicePoint>();
            foreach (var entity in entities)
            {
                if (!entity.Enabled) continue;

                var point = new Core.Models.DevicePoint
                {
                    Id = entity.Id,
                    Name = entity.Name,
                    ControlAddress = entity.ControlAddress,
                    StatusAddress = entity.StatusAddress,
                    DptType = entity.DptType,
                    Area = entity.Area,
                    Room = entity.Room,
                    LocationPath = entity.LocationPath,
                    GatewayId = entity.GatewayId,
                    EtsDeviceId = entity.EtsDeviceId,
                    Enabled = entity.Enabled,
                    Unit = entity.Unit,
                    MinValue = entity.MinValue,
                    MaxValue = entity.MaxValue
                };

                if (Enum.TryParse<Core.Models.DeviceType>(entity.DeviceType, true, out var dt))
                {
                    point.DeviceType = dt;
                }

                point.SetMetadataJson(entity.MetadataJson);
                points.Add(point);
            }

            if (points.Count == 0)
            {
                return ApiResponse<object>.Success(new
                {
                    total = 0,
                    synced = 0,
                    message = "没有可同步的设备点位"
                });
            }

            try
            {
                var syncedCount = await _fuxaConnector.SyncDevicePointsAsync(points);

                _logger.LogInformation("FUXA Tag 同步完成: Total={Total}, Synced={Synced}",
                    points.Count, syncedCount);

                return ApiResponse<object>.Success(new
                {
                    total = points.Count,
                    synced = syncedCount,
                    message = $"成功同步 {syncedCount}/{points.Count} 个设备点位"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "FUXA Tag 同步失败");
                return ApiResponse<object>.Error(500, "Tag 同步失败: " + ex.Message);
            }
        }

        /// <summary>
        /// 连接 FUXA Server。
        /// 需要认证。
        /// </summary>
        /// <returns>连接结果。</returns>
        [HttpPost("connect")]
        [Authorize]
        public async Task<ApiResponse<object>> Connect()
        {
            if (_fuxaConnector.IsConnected)
            {
                return ApiResponse<object>.Success(new
                {
                    connected = true,
                    message = "FUXA Server 已连接"
                });
            }

            try
            {
                var success = await _fuxaConnector.ConnectAsync();

                if (success)
                {
                    _logger.LogInformation("FUXA Server 连接成功");
                    return ApiResponse<object>.Success(new
                    {
                        connected = true,
                        message = "连接成功"
                    });
                }
                else
                {
                    return ApiResponse<object>.Error(503, "连接 FUXA Server 失败");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "连接 FUXA Server 异常");
                return ApiResponse<object>.Error(500, "连接异常: " + ex.Message);
            }
        }

        /// <summary>
        /// 断开 FUXA Server 连接。
        /// 需要认证。
        /// </summary>
        /// <returns>断开结果。</returns>
        [HttpPost("disconnect")]
        [Authorize]
        public async Task<ApiResponse<object>> Disconnect()
        {
            if (!_fuxaConnector.IsConnected)
            {
                return ApiResponse<object>.Success(new
                {
                    connected = false,
                    message = "FUXA Server 未连接"
                });
            }

            try
            {
                await _fuxaConnector.DisconnectAsync();

                _logger.LogInformation("FUXA Server 连接已断开");

                return ApiResponse<object>.Success(new
                {
                    connected = false,
                    message = "已断开连接"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "断开 FUXA Server 连接异常");
                return ApiResponse<object>.Error(500, "断开连接异常: " + ex.Message);
            }
        }
    }
}
