namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 5.001 (Percentage) — 百分比 handler。
    /// 编码：0-100 → 1 字节 (0-255 映射)
    /// 解码："XX %" (0-255 映射回 0-100%)
    /// </summary>
    public class Dpt5PercentageHandler : DptHandlerBase
    {
        /// <inheritdoc/>
        public override string DptType => "5.001";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            return ExtractDptCode(dptType) == "5.001";
        }

        /// <inheritdoc/>
        public override byte[] Encode(object value)
        {
            double pct = ParseDouble(value?.ToString() ?? "0", 0);
            pct = Math.Max(0, Math.Min(100, pct));
            return new byte[] { (byte)Math.Round(pct * 255.0 / 100.0) };
        }

        /// <inheritdoc/>
        public override string Decode(byte[] data)
        {
            byte b = data != null && data.Length > 0 ? data[0] : (byte)0;
            return $"{Math.Round(b * 100.0 / 255.0)} %";
        }

        /// <inheritdoc/>
        public override object DecodeToObject(byte[] data)
        {
            byte b = data != null && data.Length > 0 ? data[0] : (byte)0;
            return Math.Round(b * 100.0 / 255.0);
        }

        private static double ParseDouble(string strVal, double defaultValue)
        {
            return double.TryParse(strVal, out double d) ? d : defaultValue;
        }
    }
}
