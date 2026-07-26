namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 6.001 (8-bit Signed) — 有符号字节 handler。
    /// 编码：int (-128~127) → 1 字节
    /// 解码："XX %" (有符号百分比) 或 "XX"
    /// </summary>
    public class Dpt6UnsignedHandler : DptHandlerBase
    {
        /// <inheritdoc/>
        public override string DptType => "6.001";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            return GetMajorPrefix(ExtractDptCode(dptType)) == "6.";
        }

        /// <inheritdoc/>
        public override byte[] Encode(object value)
        {
            int n = int.TryParse(value?.ToString(), out int v) ? v : 0;
            n = Math.Max(-128, Math.Min(127, n));
            return new byte[] { (byte)(sbyte)n };
        }

        /// <inheritdoc/>
        public override string Decode(byte[] data)
        {
            if (data == null || data.Length == 0) return "0";
            sbyte sb = (sbyte)data[0];
            return $"{sb} %";
        }

        /// <inheritdoc/>
        public override object DecodeToObject(byte[] data)
        {
            if (data == null || data.Length == 0) return 0;
            return (int)(sbyte)data[0];
        }
    }
}
