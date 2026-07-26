using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Fuxa
{
    /// <summary>
    /// FUXA Tag 值更新事件参数。
    /// </summary>
    public class FuxaTagUpdatedEventArgs : EventArgs
    {
        /// <summary>Tag 名称</summary>
        public string TagName { get; }

        /// <summary>Tag 地址（对应 KNX 组地址）</summary>
        public string Address { get; }

        /// <summary>当前值</summary>
        public string Value { get; }

        /// <summary>更新时间（UTC）</summary>
        public DateTime Timestamp { get; } = DateTime.UtcNow;

        /// <summary>
        /// 构造 Tag 更新事件参数。
        /// </summary>
        public FuxaTagUpdatedEventArgs(string tagName, string address, string value)
        {
            TagName = tagName ?? string.Empty;
            Address = address ?? string.Empty;
            Value = value ?? string.Empty;
        }
    }

    /// <summary>
    /// FUXA Tag 模型 — 对应 FUXA Server 中的一个数据标签。
    /// </summary>
    public class FuxaTag
    {
        /// <summary>Tag ID（FUXA 服务器分配）</summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>Tag 名称（snake_case，如 floor_3_room_301_light_1）</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>地址（对应 KNX 组地址，如 "1/1/1"）</summary>
        public string Address { get; set; } = string.Empty;

        /// <summary>数据类型（"boolean" / "number" / "string"）</summary>
        public string Type { get; set; } = "boolean";

        /// <summary>描述</summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>当前值</summary>
        public string Value { get; set; } = string.Empty;
    }

    /// <summary>
    /// FUXA 服务器信息。
    /// </summary>
    public class FuxaServerInfo
    {
        /// <summary>服务器版本</summary>
        public string Version { get; set; } = string.Empty;

        /// <summary>运行状态</summary>
        public string Status { get; set; } = "unknown";

        /// <summary>Tag 数量</summary>
        public int TagCount { get; set; }

        /// <summary>连接的设备数量</summary>
        public int DeviceCount { get; set; }
    }

    /// <summary>
    /// FUXA 连接器接口 — 负责与 FUXA Server REST API 交互，同步 DevicePoint 到 FUXA Tag。
    /// 支持两种同步模式：
    /// 1. REST API 直接同步 — 通过 HTTP 调用 FUXA REST API 创建/更新/删除 Tag；
    /// 2. MQTT 间接同步 — 通过 IMqttBridge 双向桥接，FUXA 订阅 MQTT 主题获取实时值。
    /// </summary>
    public interface IFuxaConnector
    {
        /// <summary>是否已连接到 FUXA Server</summary>
        bool IsConnected { get; }

        /// <summary>Tag 值更新事件</summary>
        event EventHandler<FuxaTagUpdatedEventArgs>? OnTagUpdated;

        /// <summary>
        /// 异步连接 FUXA Server。
        /// </summary>
        /// <returns>连接是否成功。</returns>
        Task<bool> ConnectAsync();

        /// <summary>
        /// 异步断开 FUXA Server 连接。
        /// </summary>
        /// <returns>断开任务。</returns>
        Task DisconnectAsync();

        /// <summary>
        /// 获取所有 FUXA Tag 列表。
        /// </summary>
        /// <returns>Tag 列表。</returns>
        Task<List<FuxaTag>> GetTagsAsync();

        /// <summary>
        /// 创建 FUXA Tag。
        /// </summary>
        /// <param name="tag">Tag 配置。</param>
        /// <returns>创建是否成功。</returns>
        Task<bool> CreateTagAsync(FuxaTag tag);

        /// <summary>
        /// 更新 FUXA Tag。
        /// </summary>
        /// <param name="tagId">Tag ID。</param>
        /// <param name="tag">更新后的 Tag 配置。</param>
        /// <returns>更新是否成功。</returns>
        Task<bool> UpdateTagAsync(string tagId, FuxaTag tag);

        /// <summary>
        /// 删除 FUXA Tag。
        /// </summary>
        /// <param name="tagId">Tag ID。</param>
        /// <returns>删除是否成功。</returns>
        Task<bool> DeleteTagAsync(string tagId);

        /// <summary>
        /// 批量同步 DevicePoint 到 FUXA Tag。
        /// 遍历所有设备点位，为每个点位创建或更新对应的 FUXA Tag。
        /// Tag 命名规则：{location_path}_{device_name}（snake_case）。
        /// </summary>
        /// <param name="points">设备点位列表。</param>
        /// <returns>同步成功的数量。</returns>
        Task<int> SyncDevicePointsAsync(IEnumerable<DevicePoint> points);

        /// <summary>
        /// 获取 FUXA 服务器信息。
        /// </summary>
        /// <returns>服务器信息。</returns>
        Task<FuxaServerInfo?> GetServerInfoAsync();
    }
}
