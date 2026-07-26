namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 3.008 (Step Control) — 步进控制 handler。
    /// 4-bit 格式：bit3=方向(0增/1减)，bit0-2=步数(0=停止)
    /// 编码：解析 "up 3"/"down 3"/"stop" → 1 字节
    /// 解码："Dim Up 3" / "Dim Down 3" / "Stop"
    /// </summary>
    public class Dpt2StepHandler : DptHandlerBase
    {
        /// <inheritdoc/>
        public override string DptType => "3.008";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            return GetMajorPrefix(ExtractDptCode(dptType)) == "3.";
        }

        /// <inheritdoc/>
        public override byte[] Encode(object value)
        {
            string strVal = value?.ToString() ?? "";
            string lower = strVal.ToLowerInvariant().Trim();

            if (lower == "stop" || lower == "0")
                return new byte[] { 0 };

            string[] parts = lower.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                int direction = parts[0] == "down" ? 1 : 0;
                if (int.TryParse(parts[1], out int steps))
                {
                    steps = Math.Max(0, Math.Min(7, steps));
                    return new byte[] { (byte)((direction << 3) | steps) };
                }
            }

            if (byte.TryParse(strVal, out byte b))
                return new byte[] { b };

            return new byte[] { 0 };
        }

        /// <inheritdoc/>
        public override string Decode(byte[] data)
        {
            byte b = data != null && data.Length > 0 ? data[0] : (byte)0;
            int direction = (b >> 3) & 0x01;
            int steps = b & 0x07;

            if (steps == 0) return "Stop";
            return direction == 0 ? $"Step Up {steps}" : $"Step Down {steps}";
        }

        /// <inheritdoc/>
        public override object DecodeToObject(byte[] data)
        {
            byte b = data != null && data.Length > 0 ? data[0] : (byte)0;
            return (int)b;
        }
    }
}
