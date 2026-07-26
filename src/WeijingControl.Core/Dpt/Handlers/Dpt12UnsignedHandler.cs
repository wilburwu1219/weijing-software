using System;

namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 12.001 (4-octet Unsigned Count) — 无符号 32 位整数 handler。
    /// 编码：long → 4 字节（大端）
    /// 解码：整数字符串
    /// </summary>
    public class Dpt12UnsignedHandler : DptHandlerBase
    {
        /// <inheritdoc/>
        public override string DptType => "12.001";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            return GetMajorPrefix(ExtractDptCode(dptType)) == "12.";
        }

        /// <inheritdoc/>
        public override byte[] Encode(object value)
        {
            ulong n = ParseULong(value?.ToString() ?? "0", 0);
            return new byte[]
            {
                (byte)((n >> 24) & 0xFF),
                (byte)((n >> 16) & 0xFF),
                (byte)((n >> 8) & 0xFF),
                (byte)(n & 0xFF)
            };
        }

        /// <inheritdoc/>
        public override string Decode(byte[] data)
        {
            if (data == null || data.Length < 4) return ToHex(data ?? Array.Empty<byte>());
            uint val = ((uint)data[0] << 24) | ((uint)data[1] << 16) |
                       ((uint)data[2] << 8) | data[3];
            return val.ToString();
        }

        /// <inheritdoc/>
        public override object DecodeToObject(byte[] data)
        {
            if (data == null || data.Length < 4) return 0UL;
            uint val = ((uint)data[0] << 24) | ((uint)data[1] << 16) |
                       ((uint)data[2] << 8) | data[3];
            return (ulong)val;
        }

        private static ulong ParseULong(string strVal, ulong defaultValue)
        {
            return ulong.TryParse(strVal, out ulong n) ? n : defaultValue;
        }
    }
}
