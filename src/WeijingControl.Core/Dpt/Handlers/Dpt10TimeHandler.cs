using System;

namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 10.001 (Time) — 时间 handler。
    /// 编码：TimeSpan/"HH:mm:ss" → 3 字节 {hour, minute, second}
    /// 解码："HH:MM:SS"
    /// </summary>
    public class Dpt10TimeHandler : DptHandlerBase
    {
        /// <inheritdoc/>
        public override string DptType => "10.001";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            return GetMajorPrefix(ExtractDptCode(dptType)) == "10.";
        }

        /// <inheritdoc/>
        public override byte[] Encode(object value)
        {
            string strVal = value?.ToString() ?? "";

            if (TimeSpan.TryParse(strVal, out var ts))
            {
                return new byte[]
                {
                    (byte)(ts.Hours & 0x1F),
                    (byte)(ts.Minutes & 0x3F),
                    (byte)(ts.Seconds & 0x3F)
                };
            }

            // 手动解析 "HH:mm:ss" 或 "HH:mm"
            string[] parts = strVal.Split(':');
            if (parts.Length >= 2 &&
                int.TryParse(parts[0], out int h) &&
                int.TryParse(parts[1], out int m))
            {
                int s = parts.Length >= 3 && int.TryParse(parts[2], out int sec) ? sec : 0;
                return new byte[]
                {
                    (byte)(Math.Max(0, Math.Min(23, h)) & 0x1F),
                    (byte)(Math.Max(0, Math.Min(59, m)) & 0x3F),
                    (byte)(Math.Max(0, Math.Min(59, s)) & 0x3F)
                };
            }

            return new byte[] { 0, 0, 0 };
        }

        /// <inheritdoc/>
        public override string Decode(byte[] data)
        {
            if (data == null || data.Length < 3) return ToHex(data ?? Array.Empty<byte>());
            int hour = data[0] & 0x1F;
            int minute = data[1] & 0x3F;
            int second = data[2] & 0x3F;
            return $"{hour:D2}:{minute:D2}:{second:D2}";
        }

        /// <inheritdoc/>
        public override object DecodeToObject(byte[] data)
        {
            if (data == null || data.Length < 3) return TimeSpan.Zero;
            int hour = data[0] & 0x1F;
            int minute = data[1] & 0x3F;
            int second = data[2] & 0x3F;
            return new TimeSpan(hour, minute, second);
        }
    }
}
