using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using WeijingControl.Api.Models;
using WeijingControl.Core.Knx;
using WeijingControl.Core.Models.Enums;

namespace WeijingControl.Api.Controllers
{
    /// <summary>
    /// 网关管理 API — 提供网关状态查询、连接/断开控制和负载统计。
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class GatewayController : ControllerBase
    {
        private readonly IGatewayManager _gatewayManager;
        private readonly ILogger<GatewayController> _logger;

        public GatewayController(
            IGatewayManager gatewayManager,
            ILogger<GatewayController> logger)
        {
            _gatewayManager = gatewayManager;
            _logger = logger;
        }

        /// <summary>获取所有网关状态</summary>
        [HttpGet]
        public ApiResponse<List<object>> GetAll()
        {
            var gateways = _gatewayManager.GetAllGateways();
            var result = gateways.Select(g => new
            {
                id = g.Id,
                name = g.Name,
                status = g.Status.ToString(),
                ipAddress = g.Config?.IpAddress ?? "",
                connected = g.Status == GatewayStatus.Connected
            }).Cast<object>().ToList();

            return ApiResponse<List<object>>.Success(result);
        }

        /// <summary>获取单个网关详情</summary>
        [HttpGet("{id}")]
        public ApiResponse<object> GetById(string id)
        {
            var gateway = _gatewayManager.GetGateway(id);
            if (gateway == null)
                return ApiResponse<object>.Error(404, "网关不存在");

            return ApiResponse<object>.Success(new
            {
                id = gateway.Id,
                name = gateway.Name,
                status = gateway.Status.ToString(),
                ipAddress = gateway.Config?.IpAddress ?? "",
                connected = gateway.Status == GatewayStatus.Connected,
                deviceCount = gateway.ActiveConnectionCount
            });
        }

        /// <summary>连接指定网关</summary>
        [HttpPost("connect/{id}")]
        [Authorize]
        public async Task<ApiResponse<object>> Connect(string id)
        {
            var gateway = _gatewayManager.GetGateway(id);
            if (gateway == null)
                return ApiResponse<object>.Error(404, "网关不存在");

            await gateway.ConnectAsync();
            _logger.LogInformation("网关已连接: Id={Id}, Name={Name}", id, gateway.Name);

            return ApiResponse<object>.Success(new { id, status = gateway.Status.ToString() });
        }

        /// <summary>断开网关</summary>
        [HttpPost("disconnect/{id}")]
        [Authorize]
        public async Task<ApiResponse<object>> Disconnect(string id)
        {
            var gateway = _gatewayManager.GetGateway(id);
            if (gateway == null)
                return ApiResponse<object>.Error(404, "网关不存在");

            await gateway.DisconnectAsync();
            _logger.LogInformation("网关已断开: Id={Id}", id);

            return ApiResponse<object>.Success(new { id, status = gateway.Status.ToString() });
        }

        /// <summary>连接所有网关</summary>
        [HttpPost("connectAll")]
        [Authorize]
        public async Task<ApiResponse<object>> ConnectAll()
        {
            await _gatewayManager.ConnectAllAsync();
            _logger.LogInformation("所有网关连接操作完成: Connected={Connected}/{Total}",
                _gatewayManager.ConnectedCount, _gatewayManager.TotalCount);

            return ApiResponse<object>.Success(new
            {
                connected = _gatewayManager.ConnectedCount,
                total = _gatewayManager.TotalCount
            });
        }

        /// <summary>网关负载统计</summary>
        [HttpGet("stats")]
        public ApiResponse<object> Stats()
        {
            var gateways = _gatewayManager.GetAllGateways();
            var connected = gateways.Count(g => g.Status == GatewayStatus.Connected);
            var disconnected = gateways.Count - connected;

            return ApiResponse<object>.Success(new
            {
                total = gateways.Count,
                connected,
                disconnected,
                connectedCount = _gatewayManager.ConnectedCount,
                gateways = gateways.Select(g => new
                {
                    id = g.Id,
                    name = g.Name,
                    status = g.Status.ToString(),
                    deviceCount = g.ActiveConnectionCount
                })
            });
        }
    }
}
