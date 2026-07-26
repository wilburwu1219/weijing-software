using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using WeijingControl.Core.Models;
using WeijingControl.Core.Storage;

namespace WeijingControl.Core.Fuxa
{
    /// <summary>
    /// FUXA REST API 连接器实现 — 通过 HTTP 调用 FUXA Server REST API 管理 Tag。
    /// 
    /// FUXA REST API 端点：
    /// - GET    /api/tags        — 获取所有 Tag
    /// - POST   /api/tags        — 创建 Tag
    /// - PUT    /api/tags/{id}   — 更新 Tag
    /// - DELETE /api/tags/{id}   — 删除 Tag
    /// - GET    /api/serverInfo   — 服务器信息
    /// 
    /// 认证：HTTP Basic Auth（Username/Password）
    /// Tag 格式：{ name, address, type, description }
    /// 
    /// DPT → FUXA 类型映射：
    /// DPT 1.001 (Switch)     → "boolean"
    /// DPT 5.001 (Percentage) → "number"
    /// DPT 9.001 (Temperature)→ "number"
    /// DPT 232.600 (RGB)      → "string"
    /// </summary>
    public class FuxaConnector : IFuxaConnector
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ConfigService _configService;
        private readonly ILogger<FuxaConnector>? _logger;

        /// <summary>HTTP 客户端名称（在 DI 中注册）</summary>
        private const string HttpClientName = "FuxaClient";

        private bool _isConnected;
        private volatile bool _disposed;

        /// <inheritdoc/>
        public bool IsConnected => _isConnected;

        /// <inheritdoc/>
        public event EventHandler<FuxaTagUpdatedEventArgs>? OnTagUpdated;

        /// <summary>
        /// 构造 FUXA 连接器。
        /// </summary>
        /// <param name="httpClientFactory">HttpClient 工厂。</param>
        /// <param name="configService">配置服务。</param>
        /// <param name="logger">日志记录器（可空）。</param>
        public FuxaConnector(
            IHttpClientFactory httpClientFactory,
            ConfigService configService,
            ILogger<FuxaConnector>? logger = null)
        {
            _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
            _configService = configService ?? throw new ArgumentNullException(nameof(configService));
            _logger = logger;
        }

        /// <inheritdoc/>
        public async Task<bool> ConnectAsync()
        {
            try
            {
                var config = _configService.GetFuxaConfig();
                _logger?.LogInformation("连接 FUXA Server: {Url}", config.GetApiBaseUrl());

                var client = CreateHttpClient(config);
                var response = await client.GetAsync("api/serverInfo");

                if (response.IsSuccessStatusCode)
                {
                    _isConnected = true;
                    _logger?.LogInformation("FUXA Server 连接成功");
                    return true;
                }

                _logger?.LogWarning("FUXA Server 连接失败: StatusCode={StatusCode}", response.StatusCode);
                _isConnected = false;
                return false;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "连接 FUXA Server 异常");
                _isConnected = false;
                return false;
            }
        }

        /// <inheritdoc/>
        public Task DisconnectAsync()
        {
            _isConnected = false;
            _logger?.LogInformation("FUXA Server 连接已断开");
            return Task.CompletedTask;
        }

        /// <inheritdoc/>
        public async Task<List<FuxaTag>> GetTagsAsync()
        {
            try
            {
                var config = _configService.GetFuxaConfig();
                var client = CreateHttpClient(config);
                var response = await client.GetAsync("api/tags");

                if (!response.IsSuccessStatusCode)
                {
                    _logger?.LogWarning("获取 FUXA Tag 列表失败: {StatusCode}", response.StatusCode);
                    return new List<FuxaTag>();
                }

                var json = await response.Content.ReadAsStringAsync();
                var tags = ParseTagsResponse(json);

                _logger?.LogDebug("获取到 {Count} 个 FUXA Tag", tags.Count);
                return tags;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "获取 FUXA Tag 列表异常");
                return new List<FuxaTag>();
            }
        }

        /// <inheritdoc/>
        public async Task<bool> CreateTagAsync(FuxaTag tag)
        {
            if (tag == null) throw new ArgumentNullException(nameof(tag));

            try
            {
                var config = _configService.GetFuxaConfig();
                var client = CreateHttpClient(config);

                var payload = new
                {
                    name = tag.Name,
                    address = tag.Address,
                    type = tag.Type,
                    description = tag.Description
                };

                var json = JsonConvert.SerializeObject(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await client.PostAsync("api/tags", content);

                if (response.IsSuccessStatusCode)
                {
                    _logger?.LogDebug("FUXA Tag 创建成功: Name={Name}, Address={Address}", tag.Name, tag.Address);
                    return true;
                }

                _logger?.LogWarning("FUXA Tag 创建失败: Name={Name}, StatusCode={StatusCode}",
                    tag.Name, response.StatusCode);
                return false;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "创建 FUXA Tag 异常: Name={Name}", tag.Name);
                return false;
            }
        }

        /// <inheritdoc/>
        public async Task<bool> UpdateTagAsync(string tagId, FuxaTag tag)
        {
            if (string.IsNullOrEmpty(tagId)) return false;
            if (tag == null) throw new ArgumentNullException(nameof(tag));

            try
            {
                var config = _configService.GetFuxaConfig();
                var client = CreateHttpClient(config);

                var payload = new
                {
                    name = tag.Name,
                    address = tag.Address,
                    type = tag.Type,
                    description = tag.Description
                };

                var json = JsonConvert.SerializeObject(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await client.PutAsync($"api/tags/{WebUtility.UrlEncode(tagId)}", content);

                if (response.IsSuccessStatusCode)
                {
                    _logger?.LogDebug("FUXA Tag 更新成功: Id={TagId}", tagId);
                    return true;
                }

                _logger?.LogWarning("FUXA Tag 更新失败: Id={TagId}, StatusCode={StatusCode}",
                    tagId, response.StatusCode);
                return false;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "更新 FUXA Tag 异常: Id={TagId}", tagId);
                return false;
            }
        }

        /// <inheritdoc/>
        public async Task<bool> DeleteTagAsync(string tagId)
        {
            if (string.IsNullOrEmpty(tagId)) return false;

            try
            {
                var config = _configService.GetFuxaConfig();
                var client = CreateHttpClient(config);

                var response = await client.DeleteAsync($"api/tags/{WebUtility.UrlEncode(tagId)}");

                if (response.IsSuccessStatusCode)
                {
                    _logger?.LogDebug("FUXA Tag 删除成功: Id={TagId}", tagId);
                    return true;
                }

                _logger?.LogWarning("FUXA Tag 删除失败: Id={TagId}, StatusCode={StatusCode}",
                    tagId, response.StatusCode);
                return false;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "删除 FUXA Tag 异常: Id={TagId}", tagId);
                return false;
            }
        }

        /// <inheritdoc/>
        public async Task<int> SyncDevicePointsAsync(IEnumerable<DevicePoint> points)
        {
            if (points == null) return 0;

            var pointList = points.ToList();
            if (pointList.Count == 0) return 0;

            _logger?.LogInformation("开始同步 {Count} 个设备点位到 FUXA Tag", pointList.Count);

            // 获取现有 Tag 列表（用于判断是创建还是更新）
            var existingTags = await GetTagsAsync();
            var existingByName = existingTags.ToDictionary(t => t.Name, t => t, StringComparer.OrdinalIgnoreCase);

            var successCount = 0;

            foreach (var point in pointList)
            {
                try
                {
                    var tagName = BuildTagName(point);
                    var tagType = MapDptToFuxaType(point.DptType);
                    var tagAddress = !string.IsNullOrEmpty(point.ControlAddress)
                        ? point.ControlAddress
                        : point.StatusAddress;

                    if (string.IsNullOrEmpty(tagAddress))
                    {
                        _logger?.LogDebug("跳过无组地址的设备点位: Name={Name}", point.Name);
                        continue;
                    }

                    var tag = new FuxaTag
                    {
                        Name = tagName,
                        Address = tagAddress,
                        Type = tagType,
                        Description = $"{point.Area}/{point.Room} - {point.Name}"
                    };

                    bool success;
                    if (existingByName.TryGetValue(tagName, out var existing) && existing != null)
                    {
                        // 更新现有 Tag
                        success = await UpdateTagAsync(existing.Id, tag);
                    }
                    else
                    {
                        // 创建新 Tag
                        success = await CreateTagAsync(tag);
                    }

                    if (success)
                    {
                        successCount++;
                        // 触发 Tag 更新事件
                        OnTagUpdated?.Invoke(this, new FuxaTagUpdatedEventArgs(tagName, tagAddress, point.CurrentValue));
                    }
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "同步单个设备点位异常: PointId={PointId}", point.Id);
                }
            }

            _logger?.LogInformation("设备点位同步完成: 成功 {Success}/{Total}", successCount, pointList.Count);
            return successCount;
        }

        /// <inheritdoc/>
        public async Task<FuxaServerInfo?> GetServerInfoAsync()
        {
            try
            {
                var config = _configService.GetFuxaConfig();
                var client = CreateHttpClient(config);
                var response = await client.GetAsync("api/serverInfo");

                if (!response.IsSuccessStatusCode)
                {
                    _logger?.LogWarning("获取 FUXA 服务器信息失败: {StatusCode}", response.StatusCode);
                    return null;
                }

                var json = await response.Content.ReadAsStringAsync();
                var info = JsonConvert.DeserializeObject<FuxaServerInfo>(json);

                if (info != null)
                {
                    _isConnected = true;
                    info.Status = "running";
                }

                return info;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "获取 FUXA 服务器信息异常");
                return null;
            }
        }

        // ═══════════════════════════════════════════════════════════════
        // 辅助方法
        // ═══════════════════════════════════════════════════════════════

        /// <summary>
        /// 创建已配置 Basic Auth 的 HttpClient。
        /// </summary>
        /// <param name="config">FUXA 配置。</param>
        /// <returns>配置好的 HttpClient 实例。</returns>
        private HttpClient CreateHttpClient(FuxaConfig config)
        {
            var client = _httpClientFactory.CreateClient(HttpClientName);
            client.BaseAddress = new Uri(config.GetApiBaseUrl());

            // Basic Auth
            var credentials = Convert.ToBase64String(
                Encoding.UTF8.GetBytes($"{config.Username}:{config.Password}"));
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Basic", credentials);

            client.Timeout = TimeSpan.FromSeconds(30);

            return client;
        }

        /// <summary>
        /// 构建 FUXA Tag 名称 — {location_path}_{device_name}（snake_case）。
        /// 示例："Building1/Floor2/Room3" + "Light 1" → "building1_floor2_room3_light_1"
        /// </summary>
        /// <param name="point">设备点位。</param>
        /// <returns>snake_case 格式的 Tag 名称。</returns>
        private static string BuildTagName(DevicePoint point)
        {
            var parts = new List<string>();

            // 位置路径
            if (!string.IsNullOrEmpty(point.LocationPath))
            {
                parts.AddRange(point.LocationPath
                    .Split('/', '\\', StringSplitOptions.RemoveEmptyEntries)
                    .Select(SanitizeToSnakeCase));
            }
            else
            {
                if (!string.IsNullOrEmpty(point.Area))
                    parts.Add(SanitizeToSnakeCase(point.Area));
                if (!string.IsNullOrEmpty(point.Room))
                    parts.Add(SanitizeToSnakeCase(point.Room));
            }

            // 设备名称
            if (!string.IsNullOrEmpty(point.Name))
            {
                parts.Add(SanitizeToSnakeCase(point.Name));
            }

            return parts.Count > 0 ? string.Join("_", parts) : $"tag_{point.Id}";
        }

        /// <summary>
        /// 将字符串转换为 snake_case 格式。
        /// 移除特殊字符，空格转下划线，统一小写。
        /// </summary>
        private static string SanitizeToSnakeCase(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;

            // 空格转下划线，移除非字母数字字符
            var result = new StringBuilder();
            foreach (var c in input.Trim())
            {
                if (char.IsLetterOrDigit(c))
                {
                    result.Append(char.ToLowerInvariant(c));
                }
                else if (c == ' ' || c == '-' || c == '_')
                {
                    if (result.Length > 0 && result[^1] != '_')
                        result.Append('_');
                }
            }

            // 移除末尾下划线
            return result.ToString().TrimEnd('_');
        }

        /// <summary>
        /// 将 DPT 类型映射到 FUXA Tag 数据类型。
        /// DPT 1.001 (Switch)      → "boolean"
        /// DPT 5.001 (Percentage)  → "number"
        /// DPT 9.001 (Temperature) → "number"
        /// DPT 232.600 (RGB)       → "string"
        /// 其他默认               → "string"
        /// </summary>
        private static string MapDptToFuxaType(string dptType)
        {
            if (string.IsNullOrEmpty(dptType)) return "string";

            var lower = dptType.ToLowerInvariant();

            if (lower.Contains("1.001") || lower.Contains("1.010") || lower.Contains("1.011"))
                return "boolean";
            if (lower.Contains("5.001") || lower.Contains("5.003") || lower.Contains("5.010"))
                return "number";
            if (lower.Contains("9.001") || lower.Contains("9.004") || lower.Contains("9.005") ||
                lower.Contains("9.007") || lower.Contains("14."))
                return "number";
            if (lower.Contains("232.600") || lower.Contains("251.600"))
                return "string";

            return "string";
        }

        /// <summary>
        /// 解析 FUXA /api/tags 响应。
        /// 兼容数组和嵌套结构。
        /// </summary>
        private static List<FuxaTag> ParseTagsResponse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<FuxaTag>();

            try
            {
                // 尝试直接反序列化为数组
                var tags = JsonConvert.DeserializeObject<List<FuxaTag>>(json);
                if (tags != null) return tags;
            }
            catch
            {
                // 可能是嵌套结构，尝试其他格式
            }

            try
            {
                // 尝试解析为对象，包含 tags 数组
                var obj = JsonConvert.DeserializeObject<Dictionary<string, object>>(json);
                if (obj != null && obj.TryGetValue("tags", out var tagsObj))
                {
                    var tagsJson = JsonConvert.SerializeObject(tagsObj);
                    var tags = JsonConvert.DeserializeObject<List<FuxaTag>>(tagsJson);
                    if (tags != null) return tags;
                }
            }
            catch
            {
                // 解析失败
            }

            return new List<FuxaTag>();
        }
    }
}
