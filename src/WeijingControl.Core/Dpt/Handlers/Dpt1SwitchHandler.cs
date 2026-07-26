namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 1.001 (Switch) — 开关 handler。
    /// 编码：bool → 1 字节 (0/1)
    /// 解码："On (1)" / "Off (0)"
    /// </summary>
    public class Dpt1SwitchHandler : DptHandlerBase
    {
        /// <inheritdoc/>
        public override string DptType => "1.001";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            var code = ExtractDptCode(dptType);
            return code == "1.001" || (code.StartsWith("1.") && code != "1.002" && code != "1.010");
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
            return b ? "On (1)" : "Off (0)";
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
