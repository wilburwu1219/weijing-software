using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WeijingControl.Api.Models;
using WeijingControl.Api.Models.Dto;
using WeijingControl.Core.Ets;
using WeijingControl.Core.Storage.SQLite.Repositories;

namespace WeijingControl.Api.Controllers
{
    /// <summary>
    /// ETS 导入 API — 上传和解析 .knxproj/.knxkeys 文件，批量导入设备点位。
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class EtsImportController : ControllerBase
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly KnxprojParser _knxprojParser;
        private readonly KnxkeysParser _knxkeysParser;
        private readonly ILogger<EtsImportController> _logger;

        public EtsImportController(
            IServiceProvider serviceProvider,
            KnxprojParser knxprojParser,
            KnxkeysParser knxkeysParser,
            ILogger<EtsImportController> logger)
        {
            _serviceProvider = serviceProvider;
            _knxprojParser = knxprojParser;
            _knxkeysParser = knxkeysParser;
            _logger = logger;
        }

        /// <summary>上传 .knxproj/.knxkeys 文件</summary>
        [HttpPost("upload")]
        [Authorize]
        public async Task<ApiResponse<object>> Upload(IFormFile? file, [FromForm] string? password = null)
        {
            if (file == null || file.Length == 0)
                return ApiResponse<object>.Error(400, "未上传文件");

            var fileName = file.FileName;
            var tempDir = Path.Combine(Path.GetTempPath(), "weijing_ets_upload");
            Directory.CreateDirectory(tempDir);
            var filePath = Path.Combine(tempDir, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            _logger.LogInformation("ETS 文件已上传: {FileName}, Size={Size}KB", fileName, file.Length / 1024);

            return ApiResponse<object>.Success(new
            {
                fileName,
                filePath,
                fileSize = file.Length,
                isKnxproj = fileName.EndsWith(".knxproj", StringComparison.OrdinalIgnoreCase),
                isKnxkeys = fileName.EndsWith(".knxkeys", StringComparison.OrdinalIgnoreCase)
            });
        }

        /// <summary>解析上传的文件，返回预览数据</summary>
        [HttpPost("parse")]
        [Authorize]
        public async Task<ApiResponse<object>> Parse([FromBody] EtsImportRequest request)
        {
            if (string.IsNullOrEmpty(request.FilePath) || !System.IO.File.Exists(request.FilePath))
                return ApiResponse<object>.Error(400, "文件路径无效或文件不存在");

            try
            {
                var isKnxproj = request.FilePath.EndsWith(".knxproj", StringComparison.OrdinalIgnoreCase);
                var isKnxkeys = request.FilePath.EndsWith(".knxkeys", StringComparison.OrdinalIgnoreCase);

                if (isKnxproj)
                {
                    var projectData = await _knxprojParser.ParseAsync(request.FilePath);
                    var devicePoints = EtsDataConverter.ConvertToDevicePoints(projectData);

                    return ApiResponse<object>.Success(new
                    {
                        type = "knxproj",
                        etsVersion = projectData.Version,
                        projectName = projectData.ProjectName,
                        devicePointCount = devicePoints.Count,
                        groupAddressCount = projectData.GroupAddresses?.Count ?? 0,
                        preview = devicePoints.Take(20).Select(dp => new
                        {
                            name = dp.Name,
                            controlAddress = dp.ControlAddress,
                            statusAddress = dp.StatusAddress,
                            dptType = dp.DptType,
                            locationPath = dp.LocationPath
                        })
                    });
                }

                if (isKnxkeys)
                {
                    var canParse = _knxkeysParser.CanParse(request.FilePath);

                    object? keysData = null;
                    if (canParse && !string.IsNullOrEmpty(request.Password))
                    {
                        try
                        {
                            keysData = await _knxkeysParser.ParseAsync(request.FilePath, request.Password);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "knxkeys 解析失败（可能密码错误）");
                        }
                    }

                    return ApiResponse<object>.Success(new
                    {
                        type = "knxkeys",
                        canParse,
                        supported = canParse,
                        data = keysData
                    });
                }

                return ApiResponse<object>.Error(400, "不支持的文件格式，仅支持 .knxproj 和 .knxkeys");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ETS 文件解析异常: {FilePath}", request.FilePath);
                return ApiResponse<object>.Error(500, $"解析失败: {ex.Message}");
            }
        }

        /// <summary>确认导入（批量写入 SQLite）</summary>
        [HttpPost("import")]
        [Authorize]
        public async Task<ApiResponse<EtsImportResult>> Import([FromBody] EtsImportRequest request)
        {
            if (string.IsNullOrEmpty(request.FilePath) || !System.IO.File.Exists(request.FilePath))
                return ApiResponse<EtsImportResult>.Error(400, "文件路径无效或文件不存在");

            try
            {
                var projectData = await _knxprojParser.ParseAsync(request.FilePath);
                var result = new EtsImportResult
                {
                    EtsVersion = projectData.Version ?? "Unknown",
                    ProjectName = projectData.ProjectName ?? "Unknown"
                };

                if (request.ImportDevicePoints)
                {
                    var importPoints = EtsDataConverter.ConvertToDevicePoints(projectData);
                    using var scope = _serviceProvider.CreateScope();
                    var repo = scope.ServiceProvider.GetRequiredService<IDevicePointRepository>();

                    foreach (var dp in importPoints)
                    {
                        if (!string.IsNullOrEmpty(request.DefaultGatewayId))
                            dp.GatewayId = request.DefaultGatewayId;

                        var entity = new Core.Storage.SQLite.Entities.DevicePointEntity
                        {
                            Id = dp.Id,
                            Name = dp.Name,
                            DeviceType = dp.DeviceType.ToString(),
                            ControlAddress = dp.ControlAddress,
                            StatusAddress = dp.StatusAddress,
                            DptType = dp.DptType,
                            Area = dp.Area,
                            Room = dp.Room,
                            LocationPath = dp.LocationPath,
                            GatewayId = dp.GatewayId,
                            EtsDeviceId = dp.EtsDeviceId,
                            Unit = dp.Unit,
                            MinValue = dp.MinValue,
                            MaxValue = dp.MaxValue,
                            Enabled = true,
                            MetadataJson = dp.GetMetadataJson()
                        };

                        await repo.AddAsync(entity);
                        result.DevicePointCount++;
                    }

                    await repo.SaveChangesAsync();
                }

                if (request.ImportGroupAddresses && projectData.GroupAddresses != null)
                {
                    result.GroupAddressCount = projectData.GroupAddresses.Count;
                }

                _logger.LogInformation("ETS 导入完成: Devices={Devices}, Groups={Groups}",
                    result.DevicePointCount, result.GroupAddressCount);

                return ApiResponse<EtsImportResult>.Success(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ETS 导入异常");
                return ApiResponse<EtsImportResult>.Error(500, $"导入失败: {ex.Message}");
            }
        }

        /// <summary>导入历史</summary>
        [HttpGet("history")]
        public async Task<ApiResponse<object>> History()
        {
            using var scope = _serviceProvider.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IDevicePointRepository>();
            var allPoints = await repo.GetAllAsync();

            var etsPoints = allPoints
                .Where(p => !string.IsNullOrEmpty(p.EtsDeviceId))
                .GroupBy(p => p.LocationPath?.Split('/')[0] ?? "Unknown")
                .Select(g => new { area = g.Key, count = g.Count() })
                .ToList();

            return ApiResponse<object>.Success(new
            {
                totalEtsPoints = etsPoints.Sum(x => x.count),
                byArea = etsPoints
            });
        }
    }
}
