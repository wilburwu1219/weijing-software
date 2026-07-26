namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 5.010 (Scaling) — 缩放 handler。
    /// 编码：0-255 → 1 字节
    /// 解码："XX" (原始字节值)
    /// </summary>
    public class Dpt5ScalingHandler : DptHandlerBase
    {
        /// <inheritdoc/>
        public override string DptType => "5.010";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            var code = ExtractDptCode(dptType);
            return code == "5.010" || (GetMajorPrefix(code) == "5." && code != "5.001");
        }

        /// <inheritdoc/>
        public override byte[] Encode(object value)
        {
            byte b = byte.TryParse(value?.ToString(), out byte v) ? v : (byte)0;
            return new byte[] { b };
        }

        /// <inheritdoc/>
        public override string Decode(byte[] data)
        {
            byte b = data != null && data.Length > 0 ? data[0] : (byte)0;
            return $"{b}";
        }

        /// <inheritdoc/>
        public override object DecodeToObject(byte[] data)
        {
            return data != null && data.Length > 0 ? (int)data[0] : 0;
        }
    }
}
