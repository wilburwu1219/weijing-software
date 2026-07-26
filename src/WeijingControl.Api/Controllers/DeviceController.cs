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
using WeijingControl.Core.Dpt;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models;
using WeijingControl.Core.Storage.SQLite.Repositories;

namespace WeijingControl.Api.Controllers
{
    /// <summary>
    /// 设备点位管理 API — 提供设备查询、控制和状态读取功能。
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class DeviceController : ControllerBase
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IGatewayManager _gatewayManager;
        private readonly IDptProcessor _dptProcessor;
        private readonly ILogger<DeviceController> _logger;

        public DeviceController(
            IServiceProvider serviceProvider,
            IGatewayManager gatewayManager,
            IDptProcessor dptProcessor,
            ILogger<DeviceController> logger)
        {
            _serviceProvider = serviceProvider;
            _gatewayManager = gatewayManager;
            _dptProcessor = dptProcessor;
            _logger = logger;
        }

        /// <summary>获取所有设备点位（支持 location/gatewayId 过滤）</summary>
        [HttpGet]
        public async Task<ApiResponse<List<DevicePoint>>> GetAll(
            [FromQuery] string? location = null,
            [FromQuery] string? gatewayId = null)
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IDevicePointRepository>();

            List<DevicePoint> points;

            if (!string.IsNullOrEmpty(location))
            {
                var entities = await repo.GetByLocationAsync(location);
                points = entities.Select(ConvertEntityToModel).ToList();
            }
            else if (!string.IsNullOrEmpty(gatewayId))
            {
                var entities = await repo.GetByGatewayAsync(gatewayId);
                points = entities.Select(ConvertEntityToModel).ToList();
            }
            else
            {
                var entities = await repo.GetAllAsync();
                points = entities.Select(ConvertEntityToModel).ToList();
            }

            return ApiResponse<List<DevicePoint>>.Success(points);
        }

        /// <summary>获取单个设备点位</summary>
        [HttpGet("{id}")]
        public async Task<ApiResponse<DevicePoint>> GetById(string id)
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IDevicePointRepository>();
            var entity = await repo.GetByIdAsync(id);

            if (entity == null)
                return ApiResponse<DevicePoint>.Error(404, "设备点位不存在");

            return ApiResponse<DevicePoint>.Success(ConvertEntityToModel(entity));
        }

        /// <summary>控制设备（pointId + value → KNX 写入）</summary>
        [HttpPost("control")]
        [Authorize]
        public async Task<ApiResponse<object>> Control([FromBody] DeviceControlRequest request)
        {
            if (request == null || string.IsNullOrEmpty(request.PointId))
                return ApiResponse<object>.Error(400, "缺少 pointId");

            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IDevicePointRepository>();
            var entity = await repo.GetByIdAsync(request.PointId);

            if (entity == null)
                return ApiResponse<object>.Error(404, "设备点位不存在");

            var groupAddress = !string.IsNullOrEmpty(entity.ControlAddress)
                ? entity.ControlAddress
                : entity.StatusAddress;

            if (string.IsNullOrEmpty(groupAddress))
                return ApiResponse<object>.Error(400, "设备点位无组地址");

            var dptType = !string.IsNullOrEmpty(entity.DptType) ? entity.DptType : "DPT 1.001 (Switch)";
            var encodedData = _dptProcessor.Encode(request.Value, dptType);

            var success = await _gatewayManager.WriteGroupValueAsync(groupAddress, encodedData);

            if (!success)
                return ApiResponse<object>.Error(500, "写入 KNX 总线失败");

            _logger.LogInformation("设备控制成功: PointId={PointId}, Value={Value}", request.PointId, request.Value);
            return ApiResponse<object>.Success(new { pointId = request.PointId, value = request.Value, success = true });
        }

        /// <summary>批量控制设备</summary>
        [HttpPost("batchControl")]
        [Authorize]
        public async Task<ApiResponse<BatchControlResult>> BatchControl([FromBody] BatchControlRequest request)
        {
            if (request?.Controls == null || request.Controls.Count == 0)
                return ApiResponse<BatchControlResult>.Error(400, "控制列表为空");

            var result = new BatchControlResult { Total = request.Controls.Count };

            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IDevicePointRepository>();

            foreach (var control in request.Controls)
            {
                try
                {
                    var entity = await repo.GetByIdAsync(control.PointId);
                    if (entity == null)
                    {
                        result.Failed++;
                        result.FailedPointIds.Add(control.PointId);
                        continue;
                    }

                    var groupAddress = !string.IsNullOrEmpty(entity.ControlAddress)
                        ? entity.ControlAddress
                        : entity.StatusAddress;

                    if (string.IsNullOrEmpty(groupAddress))
                    {
                        result.Failed++;
                        result.FailedPointIds.Add(control.PointId);
                        continue;
                    }

                    var dptType = !string.IsNullOrEmpty(entity.DptType) ? entity.DptType : "DPT 1.001 (Switch)";
                    var encodedData = _dptProcessor.Encode(control.Value, dptType);
                    var success = await _gatewayManager.WriteGroupValueAsync(groupAddress, encodedData);

                    if (success)
                        result.Success++;
                    else
                    {
                        result.Failed++;
                        result.FailedPointIds.Add(control.PointId);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "批量控制单个设备异常: PointId={PointId}", control.PointId);
                    result.Failed++;
                    result.FailedPointIds.Add(control.PointId);
                }
            }

            return ApiResponse<BatchControlResult>.Success(result);
        }

        /// <summary>主动读取设备状态（发送 Read 请求）</summary>
        [HttpGet("poll/{id}")]
        [Authorize]
        public async Task<ApiResponse<object>> Poll(string id)
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IDevicePointRepository>();
            var entity = await repo.GetByIdAsync(id);

            if (entity == null)
                return ApiResponse<object>.Error(404, "设备点位不存在");

            var groupAddress = !string.IsNullOrEmpty(entity.StatusAddress)
                ? entity.StatusAddress
                : entity.ControlAddress;

            if (string.IsNullOrEmpty(groupAddress))
                return ApiResponse<object>.Error(400, "设备点位无组地址");

            var success = await _gatewayManager.RequestGroupValueAsync(groupAddress);

            return ApiResponse<object>.Success(new { pointId = id, address = groupAddress, requestSent = success });
        }

        /// <summary>
        /// 将 DevicePointEntity 转换为 DevicePoint 模型。
        /// </summary>
        private static DevicePoint ConvertEntityToModel(Core.Storage.SQLite.Entities.DevicePointEntity entity)
        {
            var point = new DevicePoint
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

            if (Enum.TryParse<DeviceType>(entity.DeviceType, true, out var dt))
                point.DeviceType = dt;

            point.SetMetadataJson(entity.MetadataJson);
            return point;
        }
    }
}
