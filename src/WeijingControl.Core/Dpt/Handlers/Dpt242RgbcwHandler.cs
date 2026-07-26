using System;

namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 242.600 (RGBW Color) — 6 字节 RGBW + 色温 handler。
    /// 数据格式：R(1) G(1) B(1) W(1) C_high(1) C_low(1) = 6 字节
    /// 编码："R,G,B,W,C" → 6 字节（C 为 16 位色温，大端）
    /// 解码："RGBW(R,G,B,W,C)"
    /// </summary>
    public class Dpt242RgbcwHandler : DptHandlerBase
    {
        /// <inheritdoc/>
        public override string DptType => "242.600";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            return GetMajorPrefix(ExtractDptCode(dptType)) == "242.";
        }

        /// <inheritdoc/>
        public override byte[] Encode(object value)
        {
            string strVal = value?.ToString() ?? "0,0,0,0,0";
            return EncodeRgbcw(strVal);
        }

        /// <inheritdoc/>
        public override string Decode(byte[] data)
        {
            if (data == null || data.Length < 6) return ToHex(data ?? Array.Empty<byte>());
            int r = data[0];
            int g = data[1];
            int b = data[2];
            int w = data[3];
            int c = (data[4] << 8) | data[5];
            return $"RGBW({r},{g},{b},{w},{c})";
        }

        /// <inheritdoc/>
        public override object DecodeToObject(byte[] data)
        {
            if (data == null || data.Length < 6) return new byte[] { 0, 0, 0, 0, 0, 0 };
            return new byte[] { data[0], data[1], data[2], data[3], data[4], data[5] };
        }

        /// <summary>
        /// 编码 RGBCW 值：支持 "R,G,B,W,C" 和 "#RRGGBB WW CCCC" 格式。
        /// C 为色温值（0-65535），W 为白光亮度（0-255）。
        /// </summary>
        /// <param name="strVal">输入字符串</param>
        /// <returns>6 字节数组</returns>
        private static byte[] EncodeRgbcw(string strVal)
        {
            strVal = strVal.Trim();

            // 尝试 "R,G,B,W,C" 格式
            string[] parts = strVal.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 5 &&
                byte.TryParse(parts[0], out byte r) &&
                byte.TryParse(parts[1], out byte g) &&
                byte.TryParse(parts[2], out byte b) &&
                byte.TryParse(parts[3], out byte w) &&
                ushort.TryParse(parts[4], out ushort c))
            {
                return new byte[]
                {
                    r,
                    g,
                    b,
                    w,
                    (byte)((c >> 8) & 0xFF),
                    (byte)(c & 0xFF)
                };
            }

            // 降级：仅 RGB + 默认 W=0, C=0
            if (parts.Length >= 3 &&
                byte.TryParse(parts[0], out byte r2) &&
                byte.TryParse(parts[1], out byte g2) &&
                byte.TryParse(parts[2], out byte b2))
            {
                return new byte[] { r2, g2, b2, 0, 0, 0 };
            }

            // 尝试 HEX "#RRGGBB"
            string hex = strVal.Replace("0x", "").Replace("#", "").Trim();
            if (hex.Length == 6)
            {
                return new byte[]
                {
                    Convert.ToByte(hex.Substring(0, 2), 16),
                    Convert.ToByte(hex.Substring(2, 2), 16),
                    Convert.ToByte(hex.Substring(4, 2), 16),
                    0, 0, 0
                };
            }

            return new byte[] { 0, 0, 0, 0, 0, 0 };
        }
    }
}
