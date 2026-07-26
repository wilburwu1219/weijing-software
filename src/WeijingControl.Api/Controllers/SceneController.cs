using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using WeijingControl.Api.Models;
using WeijingControl.Api.Models.Dto;
using WeijingControl.Core.Models;
using WeijingControl.Core.Models.Enums;
using WeijingControl.Core.Services;

namespace WeijingControl.Api.Controllers
{
    /// <summary>
    /// 场景管理 API — 场景查询、执行、创建、更新和删除，支持全开/全关。
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class SceneController : ControllerBase
    {
        private readonly ISceneEngine _sceneEngine;
        private readonly ILogger<SceneController> _logger;

        public SceneController(
            ISceneEngine sceneEngine,
            ILogger<SceneController> logger)
        {
            _sceneEngine = sceneEngine;
            _logger = logger;
        }

        /// <summary>获取所有场景</summary>
        [HttpGet]
        public async Task<ApiResponse<List<Scene>>> GetAll()
        {
            var scenes = await _sceneEngine.GetScenesAsync();
            return ApiResponse<List<Scene>>.Success(scenes);
        }

        /// <summary>获取场景详情</summary>
        [HttpGet("{id}")]
        public async Task<ApiResponse<Scene>> GetById(string id)
        {
            var scene = await _sceneEngine.GetSceneAsync(id);
            if (scene == null)
                return ApiResponse<Scene>.Error(404, "场景不存在");

            return ApiResponse<Scene>.Success(scene);
        }

        /// <summary>执行场景</summary>
        [HttpPost("execute/{id}")]
        [Authorize]
        public async Task<ApiResponse<object>> Execute(string id)
        {
            var success = await _sceneEngine.ExecuteSceneAsync(id, SceneTriggerSource.Manual);

            if (!success)
                return ApiResponse<object>.Error(500, "场景执行失败");

            return ApiResponse<object>.Success(new { id, executed = true });
        }

        /// <summary>全开 — 所有开关设备设为 On</summary>
        [HttpPost("allOn")]
        [Authorize]
        public async Task<ApiResponse<object>> AllOn()
        {
            var success = await _sceneEngine.ExecuteAllOnAsync();
            return ApiResponse<object>.Success(new { action = "allOn", success });
        }

        /// <summary>全关 — 所有开关设备设为 Off</summary>
        [HttpPost("allOff")]
        [Authorize]
        public async Task<ApiResponse<object>> AllOff()
        {
            var success = await _sceneEngine.ExecuteAllOffAsync();
            return ApiResponse<object>.Success(new { action = "allOff", success });
        }

        /// <summary>创建场景</summary>
        [HttpPost("create")]
        [Authorize]
        public async Task<ApiResponse<Scene>> Create([FromBody] SceneCreateRequest request)
        {
            if (string.IsNullOrEmpty(request.Name))
                return ApiResponse<Scene>.Error(400, "场景名称不能为空");

            var scene = new Scene
            {
                Id = Guid.NewGuid().ToString(),
                Name = request.Name,
                Description = request.Description,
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

            if (Enum.TryParse<SceneTriggerSource>(request.TriggerSource, true, out var triggerSource))
                scene.TriggerSource = triggerSource;

            await _sceneEngine.AddSceneAsync(scene);

            _logger.LogInformation("场景已创建: Id={Id}, Name={Name}", scene.Id, scene.Name);
            return ApiResponse<Scene>.Success(scene);
        }

        /// <summary>更新场景</summary>
        [HttpPut("update/{id}")]
        [Authorize]
        public async Task<ApiResponse<object>> Update(string id, [FromBody] SceneUpdateRequest request)
        {
            var existing = await _sceneEngine.GetSceneAsync(id);
            if (existing == null)
                return ApiResponse<object>.Error(404, "场景不存在");

            existing.Name = request.Name;
            existing.Description = request.Description;
            existing.Enabled = request.Enabled;
            existing.Actions = request.Actions.Select(a => new TaskAction
            {
                PointId = a.PointId,
                PointName = a.PointName,
                TargetValue = a.TargetValue,
                SortOrder = a.SortOrder
            }).ToList();

            if (Enum.TryParse<SceneTriggerSource>(request.TriggerSource, true, out var triggerSource))
                existing.TriggerSource = triggerSource;

            await _sceneEngine.UpdateSceneAsync(existing);

            _logger.LogInformation("场景已更新: Id={Id}", id);
            return ApiResponse<object>.Success(new { id, updated = true });
        }

        /// <summary>删除场景</summary>
        [HttpDelete("delete/{id}")]
        [Authorize]
        public async Task<ApiResponse<object>> Delete(string id)
        {
            await _sceneEngine.DeleteSceneAsync(id);
            _logger.LogInformation("场景已删除: Id={Id}", id);
            return ApiResponse<object>.Success(new { id, deleted = true });
        }
    }
}
