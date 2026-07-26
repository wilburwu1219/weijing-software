using System;

namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 17.001 (Scene Number) — 场景号 handler。
    /// 编码：int → 1 字节（场景号 0-63）
    /// 解码："Scene XX"
    /// </summary>
    public class Dpt17SceneHandler : DptHandlerBase
    {
        /// <inheritdoc/>
        public override string DptType => "17.001";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            return GetMajorPrefix(ExtractDptCode(dptType)) == "17.";
        }

        /// <inheritdoc/>
        public override byte[] Encode(object value)
        {
            string strVal = value?.ToString() ?? "0";

            // 尝试从 "Scene XX" 格式提取数字
            if (strVal.StartsWith("Scene ", StringComparison.OrdinalIgnoreCase))
            {
                strVal = strVal.Substring(6).Trim();
            }

            int n = int.TryParse(strVal, out int parsed) ? parsed : 0;
            n = Math.Max(0, Math.Min(63, n));
            return new byte[] { (byte)n };
        }

        /// <inheritdoc/>
        public override string Decode(byte[] data)
        {
            if (data == null || data.Length == 0) return "Scene 0";
            int scene = data[0] & 0x3F;
            return $"Scene {scene}";
        }

        /// <inheritdoc/>
        public override object DecodeToObject(byte[] data)
        {
            if (data == null || data.Length == 0) return 0;
            return data[0] & 0x3F;
        }
    }
}
