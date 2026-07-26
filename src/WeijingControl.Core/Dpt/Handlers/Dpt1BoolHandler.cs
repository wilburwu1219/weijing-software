namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 1.002 (Bool) — 布尔 handler。
    /// 编码：bool → 1 字节 (0/1)
    /// 解码："True" / "False"
    /// </summary>
    public class Dpt1BoolHandler : DptHandlerBase
    {
        /// <inheritdoc/>
        public override string DptType => "1.002";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            return ExtractDptCode(dptType) == "1.002";
        }

        /// <inheritdoc/>
        public override byte[] Encode(object value)
        {
            bool b = ParseBool(value?.ToString() ?? "");
            return new byte[] { (byte)(b ? 1 : 0) };
        }

        /// <inheritdoc/>
        public override string Decode(byte[] data)
        {
            bool b = data != null && data.Length > 0 && (data[0] & 0x01) != 0;
            return b ? "True" : "False";
        }

        /// <inheritdoc/>
        public override object DecodeToObject(byte[] data)
        {
            return data != null && data.Length > 0 && (data[0] & 0x01) != 0;
        }

        private static bool ParseBool(string strVal)
        {
            return strVal.Equals("1", StringComparison.OrdinalIgnoreCase) ||
                   strVal.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                   strVal.Equals("on", StringComparison.OrdinalIgnoreCase);
        }
    }
}
