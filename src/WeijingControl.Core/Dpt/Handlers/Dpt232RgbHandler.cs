using System;

namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 232.600 (RGB Color) — 3 字节 RGB 颜色 handler。
    /// 编码："R,G,B" 或 "#RRGGBB" → 3 字节 {R, G, B}
    /// 解码："RGB(R,G,B)" 或 "#RRGGBB"
    /// </summary>
    public class Dpt232RgbHandler : DptHandlerBase
    {
        /// <inheritdoc/>
        public override string DptType => "232.600";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            return GetMajorPrefix(ExtractDptCode(dptType)) == "232.";
        }

        /// <inheritdoc/>
        public override byte[] Encode(object value)
        {
            string strVal = value?.ToString() ?? "0,0,0";
            return EncodeRgb(strVal);
        }

        /// <inheritdoc/>
        public override string Decode(byte[] data)
        {
            if (data == null || data.Length < 3) return ToHex(data ?? Array.Empty<byte>());
            return $"RGB({data[0]},{data[1]},{data[2]})";
        }

        /// <inheritdoc/>
        public override object DecodeToObject(byte[] data)
        {
            if (data == null || data.Length < 3) return new byte[] { 0, 0, 0 };
            return new byte[] { data[0], data[1], data[2] };
        }

        /// <summary>
        /// 编码 RGB 值：支持 "R,G,B" 和 "#RRGGBB" / "0xRRGGBB" 格式。
        /// </summary>
        /// <param name="strVal">输入字符串</param>
        /// <returns>3 字节 RGB 数组</returns>
        private static byte[] EncodeRgb(string strVal)
        {
            strVal = strVal.Trim();

            // 尝试 "R,G,B" 格式
            string[] parts = strVal.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 3 &&
                byte.TryParse(parts[0], out byte r) &&
                byte.TryParse(parts[1], out byte g) &&
                byte.TryParse(parts[2], out byte b))
            {
                return new byte[] { r, g, b };
            }

            // 尝试 HEX "#RRGGBB" 或 "0xRRGGBB"
            string hex = strVal.Replace("0x", "").Replace("#", "").Trim();
            if (hex.Length == 6)
            {
                return new byte[]
                {
                    Convert.ToByte(hex.Substring(0, 2), 16),
                    Convert.ToByte(hex.Substring(2, 2), 16),
                    Convert.ToByte(hex.Substring(4, 2), 16)
                };
            }

            return new byte[] { 0, 0, 0 };
        }
    }
}
