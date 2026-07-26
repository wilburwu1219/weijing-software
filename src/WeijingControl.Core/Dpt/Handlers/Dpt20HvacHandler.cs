using System;

namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 20.102 (HVAC Mode) — 暖通空调模式 handler。
    /// 编码：模式名称/编号 → 1 字节
    /// 解码：模式名称（Auto/Comfort/Standby/Economy/Building Protection）
    /// </summary>
    public class Dpt20HvacHandler : DptHandlerBase
    {
        /// <summary>HVAC 模式名称表（索引即编码值）</summary>
        private static readonly string[] HvacModes =
        {
            "Auto",               // 0
            "Comfort",            // 1
            "Standby",            // 2
            "Economy",            // 3
            "Building Protection",// 4
            "Building Protection" // 5 (Preheating, same display name)
        };

        /// <inheritdoc/>
        public override string DptType => "20.102";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            return GetMajorPrefix(ExtractDptCode(dptType)) == "20.";
        }

        /// <inheritdoc/>
        public override byte[] Encode(object value)
        {
            string strVal = value?.ToString() ?? "Auto";
            byte mode = ParseHvacMode(strVal);
            return new byte[] { mode };
        }

        /// <inheritdoc/>
        public override string Decode(byte[] data)
        {
            if (data == null || data.Length == 0) return HvacModes[0];
            int b = data[0];
            return b < HvacModes.Length ? HvacModes[b] : $"Unknown ({b})";
        }

        /// <inheritdoc/>
        public override object DecodeToObject(byte[] data)
        {
            if (data == null || data.Length == 0) return (byte)0;
            return data[0];
        }

        /// <summary>
        /// 解析 HVAC 模式：支持名称匹配（大小写不敏感）和数字直接解析。
        /// </summary>
        /// <param name="strVal">输入字符串</param>
        /// <returns>模式编号（0-5）</returns>
        private static byte ParseHvacMode(string strVal)
        {
            string lower = strVal.ToLowerInvariant().Trim();

            // 按名称匹配
            for (int i = 0; i < HvacModes.Length; i++)
            {
                if (HvacModes[i].ToLowerInvariant().StartsWith(lower) ||
                    lower.StartsWith(HvacModes[i].ToLowerInvariant()))
                {
                    return (byte)i;
                }
            }

            // 按数字解析
            if (byte.TryParse(strVal, out byte b))
                return (byte)Math.Min(b, (byte)(HvacModes.Length - 1));

            return 0; // 默认 Auto
        }
    }
}
