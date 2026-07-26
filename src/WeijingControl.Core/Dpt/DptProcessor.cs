using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using WeijingControl.Core.Dpt.Handlers;

namespace WeijingControl.Core.Dpt
{
    /// <summary>
    /// DPT 策略调度器 — 根据输入的 DPT 类型字符串查找匹配的 handler 并委托执行。
    /// 找不到匹配 handler 时，Decode 降级为 HEX 显示，Encode 降级为单字节解析。
    /// </summary>
    public class DptProcessor : IDptProcessor
    {
        private readonly DptRegistry _registry;
        private readonly ILogger<DptProcessor>? _logger;

        /// <summary>
        /// 构造函数。
        /// </summary>
        /// <param name="registry">DPT 注册表（如为 null 则自动创建默认实例）</param>
        /// <param name="logger">日志记录器（可选）</param>
        public DptProcessor(DptRegistry? registry = null, ILogger<DptProcessor>? logger = null)
        {
            _registry = registry ?? new DptRegistry();
            _logger = logger;
        }

        /// <inheritdoc/>
        public byte[] Encode(object value, string dptType)
        {
            var handler = FindHandler(dptType);
            if (handler != null)
            {
                try
                {
                    return handler.Encode(value);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "DPT 编码失败: dptType={DptType}, value={Value}", dptType, value);
                }
            }

            // 降级：尝试解析为单字节
            return EncodeFallback(value?.ToString() ?? string.Empty);
        }

        /// <inheritdoc/>
        public string Decode(byte[] data, string dptType)
        {
            if (data == null || data.Length == 0) return "";

            var handler = FindHandler(dptType);
            if (handler != null)
            {
                try
                {
                    return handler.Decode(data);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "DPT 解码失败: dptType={DptType}", dptType);
                }
            }

            // 降级：HEX 显示
            return BitConverter.ToString(data).Replace("-", " ");
        }

        /// <inheritdoc/>
        public object DecodeToObject(byte[] data, string dptType)
        {
            if (data == null || data.Length == 0) return string.Empty;

            var handler = FindHandler(dptType);
            if (handler != null)
            {
                try
                {
                    return handler.DecodeToObject(data);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "DPT 解码(ToObject)失败: dptType={DptType}", dptType);
                }
            }

            // 降级：返回 HEX 字符串
            return BitConverter.ToString(data).Replace("-", " ");
        }

        /// <inheritdoc/>
        public IReadOnlyList<string> GetSupportedDpts()
        {
            return _registry.GetAllRegisteredTypes();
        }

        /// <summary>
        /// 查找匹配的 DPT handler。
        /// </summary>
        /// <param name="dptType">DPT 类型字符串</param>
        /// <returns>匹配的 handler；未找到返回 null</returns>
        internal IDptHandler? FindHandler(string dptType)
        {
            return _registry.FindHandler(dptType);
        }

        /// <summary>
        /// 编码降级：尝试 byte / HEX / bool 解析。
        /// </summary>
        private static byte[] EncodeFallback(string strVal)
        {
            // 尝试解析为字节
            if (byte.TryParse(strVal, out byte b))
                return new byte[] { b };

            // 尝试 HEX 字符串 "0x..."
            if (strVal.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                string hexStr = strVal.Substring(2).Replace(" ", "");
                var bytes = new List<byte>();
                for (int i = 0; i + 1 < hexStr.Length; i += 2)
                    bytes.Add(Convert.ToByte(hexStr.Substring(i, 2), 16));
                if (bytes.Count > 0)
                    return bytes.ToArray();
            }

            // 尝试布尔
            bool boolVal = strVal.Equals("1", StringComparison.OrdinalIgnoreCase) ||
                           strVal.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                           strVal.Equals("on", StringComparison.OrdinalIgnoreCase);
            return new byte[] { (byte)(boolVal ? 1 : 0) };
        }
    }
}
