using System;
using System.Collections.Generic;

namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 9.001-9.029 (2-byte Float EIS5) — 浮点数 handler。
    /// 处理所有 DPT 9.x 子类型（共享 EIS5 编码格式）。
    /// 编码：double → 2 字节 (EIS5 格式，大端)
    /// 解码："XX.XX °C/lux/%/..." (带子类型对应单位)
    /// </summary>
    public class Dpt9FloatHandler : DptHandlerBase
    {
        /// <summary>DPT 9.x 子类型与单位映射表</summary>
        private static readonly Dictionary<string, string> SubtypeUnits = new()
        {
            { "9.001", "°C" },   // 温度
            { "9.002", "K" },    // 温差
            { "9.003", "K/h" },  // 温度变化率
            { "9.004", "lux" },  // 亮度
            { "9.005", "%" },    // 湿度
            { "9.006", "ppm" },  // 空气质量
            { "9.007", "m/s" },  // 风速
            { "9.008", "ppm" },  // 空气质量
            { "9.010", "Pa" },   // 压力
            { "9.011", "°" },    // 角度
            { "9.020", "m²/s²" } // 绝对湿度
        };

        /// <inheritdoc/>
        public override string DptType => "9.001";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            return GetMajorPrefix(ExtractDptCode(dptType)) == "9.";
        }

        /// <summary>
        /// 获取子类型对应的单位。
        /// </summary>
        private static string GetUnit(string dptType)
        {
            var code = ExtractDptCode(dptType);
            return SubtypeUnits.TryGetValue(code, out var unit) ? unit : "";
        }

        /// <inheritdoc/>
        public override byte[] Encode(object value)
        {
            double val = ParseDouble(value?.ToString() ?? "0", 0);
            return EncodeEis5(val);
        }

        /// <inheritdoc/>
        public override string Decode(byte[] data)
        {
            double val = DecodeEis5(data);
            return $"{val:F2}";
        }

        /// <summary>
        /// 带单位的解码（由 DptProcessor 通过反射或额外调用使用）。
        /// </summary>
        public string Decode(byte[] data, string dptType)
        {
            double val = DecodeEis5(data);
            string unit = GetUnit(dptType);
            return string.IsNullOrEmpty(unit) ? $"{val:F2}" : $"{val:F2} {unit}";
        }

        /// <inheritdoc/>
        public override object DecodeToObject(byte[] data)
        {
            return DecodeEis5(data);
        }

        // === EIS5 编解码 ===

        /// <summary>
        /// 解码 DPT 9.x 两字节浮点数（EIS5 格式，大端）。
        /// sign-magnitude 格式：bit15=符号，bit11-14=指数，bit0-10=尾数。
        /// </summary>
        public static double DecodeEis5(byte[] data)
        {
            if (data == null || data.Length < 2) return 0;
            int raw = (data[0] << 8) | data[1];
            int mantissa = raw & 0x07FF;
            int exponent = (raw >> 11) & 0x000F;
            if ((raw & 0x8000) != 0)
                mantissa = -mantissa;
            return (double)mantissa * Math.Pow(2, exponent) / 100.0;
        }

        /// <summary>
        /// 编码 DPT 9.x 两字节浮点数（EIS5 格式，大端）。
        /// </summary>
        public static byte[] EncodeEis5(double value)
        {
            double v = value * 100.0;
            int exponent = 0;
            double absV = Math.Abs(v);
            while (absV >= 2048 && exponent < 15)
            {
                absV /= 2;
                exponent++;
            }
            int mantissa = (int)Math.Round(Math.Abs(v) / Math.Pow(2, exponent));
            int signBit = v < 0 ? 0x8000 : 0;
            short val = (short)(signBit | (exponent << 11) | (mantissa & 0x07FF));
            byte b1 = (byte)((val >> 8) & 0xFF);
            byte b2 = (byte)(val & 0xFF);
            return new byte[] { b1, b2 };
        }

        private static double ParseDouble(string strVal, double defaultValue)
        {
            return double.TryParse(strVal, out double d) ? d : defaultValue;
        }
    }
}
