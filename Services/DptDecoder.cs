using System;
using System.Globalization;
using System.Text;
using Knx.Falcon;

namespace KnxDebugger.Services
{
    /// <summary>
    /// KNX 数据点类型 (DPT) 解码器/编码器。
    /// 支持所有主要 KNX 数据类型的智能推断解码与精确编码。
    /// </summary>
    public static class DptDecoder
    {
        // DPT 20.102 HVAC 模式名称表
        private static readonly string[] HvacModes =
        {
            "Auto", "Comfort", "Standby", "Economy",
            "Building Protection", "Building Protection (Preheating)"
        };

        // ===================== 解码入口 =====================

        /// <summary>
        /// 解码 GroupValue 为可读字符串（带单位）。
        /// 若 dptHint 非空且可识别，优先按 hint 精确解码；否则按 SizeInBit 智能推断。
        /// 始终返回非空字符串（兜底 HEX）。
        /// </summary>
        /// <param name="gv">KNX 组值</param>
        /// <param name="dptHint">DPT 类型提示，如 "DPT 9.001 (Temperature)"</param>
        /// <returns>可读字符串</returns>
        public static string Decode(GroupValue gv, string dptHint = null)
        {
            if (gv == null) return "";

            try
            {
                int bits = gv.SizeInBit;
                byte[] data = gv.Value ?? Array.Empty<byte>();
                string hint = (dptHint ?? "").Trim();

                // 优先按 hint 精确解码
                if (!string.IsNullOrEmpty(hint))
                {
                    string hinted = DecodeByHint(gv, data, bits, hint);
                    if (hinted != null) return hinted;
                }

                // 按 SizeInBit 智能推断解码
                return DecodeBySize(gv, data, bits);
            }
            catch
            {
                return ToHex(gv.Value);
            }
        }

        /// <summary>
        /// 推断 GroupValue 的 DPT 名称，用于总线监测 DPT 列显示。
        /// 纯粹基于 SizeInBit 推断，不依赖 hint。
        /// </summary>
        public static string InferDptName(GroupValue gv)
        {
            if (gv == null) return "";
            try
            {
                int bits = gv.SizeInBit;
                byte[] data = gv.Value ?? Array.Empty<byte>();

                // 短格式：SizeInBit ∈ {1,2,4}（Falcon 短格式构造时 SizeInBit 可靠）
                if (bits == 1) return "DPT 1 (1bit switch)";
                if (bits == 2) return "DPT 2 (2bit control)";
                if (bits == 4) return "DPT 3 (4bit dimming)";

                // 长格式：按字节数判断（不依赖 SizeInBit，因 Falcon 长格式构造时该字段可能不准）
                // 严格按数据宽度归类，不做值启发式（避免 1BYTE 值 0/1 被误判为 1BIT）
                int len = data.Length;
                switch (len)
                {
                    case 1: return "DPT 5 (8bit)";
                    case 2: return "DPT 9 (16bit float)";
                    case 3: return "DPT 10/232 (3byte)";
                    case 4: return "DPT 14 (32bit float)";
                    case 7: return "raw 7byte";
                    case 14: return "DPT 16 (14byte string)";
                    default: return $"raw {len}byte";
                }
            }
            catch
            {
                return "unknown";
            }
        }

        // ===================== Hint 精确解码 =====================

        /// <summary>
        /// 按 dptHint 精确解码。返回 null 表示 hint 不识别，交给 size-based 处理。
        /// </summary>
        private static string DecodeByHint(GroupValue gv, byte[] data, int bits, string hint)
        {
            try
            {
                // DPT 1.x — 1-bit 开关/启动（兼容 Falcon 把 1bit 误标为长格式的情况）
                if (HintIs(hint, "DPT 1."))
                {
                    bool b = SafeBool(gv);
                    if (HintIs(hint, "DPT 1.010"))
                        return b ? "Start (1)" : "Stop (0)";
                    return b ? "On (1)" : "Off (0)";
                }

                // DPT 2.x — 2-bit 控制
                if (HintIs(hint, "DPT 2."))
                    return DecodeDpt2(data);

                // DPT 3.x — 4-bit 调光/百叶窗
                if (HintIs(hint, "DPT 3."))
                    return DecodeDpt3(data, HintIs(hint, "DPT 3.008"));

                // DPT 5.001 — 百分比 (0-255 映射 0-100%)
                if (HintIs(hint, "DPT 5.001"))
                {
                    byte b = (byte)gv;
                    return $"{Math.Round(b * 100.0 / 255.0)}%";
                }

                // DPT 5.010 — 计数 0-255
                if (HintIs(hint, "DPT 5.010") || HintIs(hint, "DPT 5."))
                {
                    byte b = (byte)gv;
                    return $"{b}";
                }

                // DPT 6.x — 8-bit 有符号
                if (HintIs(hint, "DPT 6."))
                {
                    sbyte sb = (sbyte)(byte)gv;
                    if (HintIs(hint, "DPT 6.001"))
                        return $"{sb}%";
                    return $"{sb}";
                }

                // DPT 7.x — 16-bit 无符号整数 (大端)
                if (HintIs(hint, "DPT 7."))
                {
                    ushort val = ReadUInt16BigEndian(data);
                    if (HintIs(hint, "DPT 7.001")) return $"{val} mV";
                    if (HintIs(hint, "DPT 7.012")) return $"{val} mA";
                    return $"{val}";
                }

                // DPT 9.x — 16-bit EIS5 浮点
                if (HintIs(hint, "DPT 9."))
                {
                    double val = DecodeEis5(data);
                    if (HintIs(hint, "DPT 9.001")) return $"{val:F1} °C";
                    if (HintIs(hint, "DPT 9.004")) return $"{val:F1} lux";
                    if (HintIs(hint, "DPT 9.005")) return $"{val:F1} %";
                    if (HintIs(hint, "DPT 9.007")) return $"{val:F1} m/s";
                    return $"{val:F2}";
                }

                // DPT 10.x — 24-bit 时间
                if (HintIs(hint, "DPT 10."))
                    return DecodeDpt10(data);

                // DPT 11.x — 24-bit 日期
                if (HintIs(hint, "DPT 11."))
                    return DecodeDpt11(data);

                // DPT 12.x — 32-bit 无符号计数 (大端)
                if (HintIs(hint, "DPT 12."))
                {
                    uint val = ReadUInt32BigEndian(data);
                    return $"{val}";
                }

                // DPT 13.x — 32-bit 有符号整数 (大端)
                if (HintIs(hint, "DPT 13."))
                {
                    int val = ReadInt32BigEndian(data);
                    if (HintIs(hint, "DPT 13.010")) return $"{val} kWh";
                    return $"{val}";
                }

                // DPT 14.x — 32-bit IEEE754 浮点
                if (HintIs(hint, "DPT 14."))
                {
                    double val = (double)gv;
                    if (HintIs(hint, "DPT 14.000")) return $"{val:F3} A";
                    if (HintIs(hint, "DPT 14.006")) return $"{val:F1} W";
                    return $"{val:F3}";
                }

                // DPT 16.x — 112-bit ASCII 字符串
                if (HintIs(hint, "DPT 16."))
                    return DecodeDpt16(data);

                // DPT 17.x — 8-bit 场景号
                if (HintIs(hint, "DPT 17."))
                {
                    byte b = (byte)gv;
                    return $"Scene {b}";
                }

                // DPT 19.x — 64-bit 日期时间
                if (HintIs(hint, "DPT 19."))
                    return DecodeDpt19(data);

                // DPT 20.x — 8-bit HVAC 模式
                if (HintIs(hint, "DPT 20."))
                {
                    byte b = (byte)gv;
                    return b < HvacModes.Length ? HvacModes[b] : $"Unknown ({b})";
                }

                // DPT 232.x — 24-bit RGB
                if (HintIs(hint, "DPT 232."))
                    return DecodeDpt232(data);

                return null; // hint 不识别，交给 size-based
            }
            catch
            {
                return null; // 解码异常，交给 size-based
            }
        }

        // ===================== Size 智能推断解码 =====================

        /// <summary>
        /// 按 SizeInBit 智能推断解码。所有分支都有 try/catch 兜底返回 HEX。
        /// </summary>
        private static string DecodeBySize(GroupValue gv, byte[] data, int bits)
        {
            try
            {
                // 短格式：SizeInBit ∈ {1,2,4}（Falcon 短格式构造时 SizeInBit 可靠）
                if (bits == 1) // DPT 1.x 开关
                {
                    bool b = SafeBool(gv);
                    return b ? "On (1)" : "Off (0)";
                }
                if (bits == 2) return DecodeDpt2(data); // DPT 2.x 控制
                if (bits == 4) return DecodeDpt3(data, false); // DPT 3.x 调光

                // 长格式：按字节数判断（不依赖 SizeInBit，因 Falcon 长格式构造时该字段可能不准）
                // 严格按数据宽度归类，不做值启发式（避免 1BYTE 值 0/1 被误判为 1BIT）
                int len = data.Length;
                switch (len)
                {
                    case 1: // DPT 5.x — 显示原始字节值 + HEX
                        {
                            byte bVal = data[0];
                            return $"{bVal} (0x{bVal:X2})";
                        }
                    case 2: // DPT 9.x EIS5 浮点
                        {
                            double f16 = DecodeEis5(data);
                            return $"{f16:F2} ({ToHex(data)})";
                        }
                    case 3: // DPT 10 时间 / DPT 232 RGB
                        {
                            int hour = data[0] & 0x1F;
                            int minute = data[1] & 0x3F;
                            int second = data[2] & 0x3F;
                            if (hour <= 23 && minute <= 59 && second <= 59)
                                return $"{hour:D2}:{minute:D2}:{second:D2}";
                            return DecodeDpt232(data);
                        }
                    case 4: // DPT 14 IEEE754 (优先) / DPT 13 有符号
                        {
                            try
                            {
                                double f32 = (double)gv;
                                if (!double.IsNaN(f32) && !double.IsInfinity(f32))
                                    return $"{f32:F3} ({ToHex(data)})";
                            }
                            catch { }
                            int i32 = ReadInt32BigEndian(data);
                            return $"{i32} ({ToHex(data)})";
                        }
                    case 7: return ToHex(data); // 7 字节 — HEX 兜底
                    case 14: return DecodeDpt16(data); // DPT 16 ASCII
                    default: return ToHex(data); // 其它 — HEX 兜底
                }
            }
            catch
            {
                return ToHex(data);
            }
        }

        // ===================== 各 DPT 解码辅助方法 =====================

        /// <summary>
        /// 安全读取 GroupValue 的布尔值。兼容 Falcon 把 1bit 报文误标为长格式
        /// （new GroupValue(byte)）的情况：优先 (bool)gv 转换；失败则取原始字节最低位。
        /// </summary>
        private static bool SafeBool(GroupValue gv)
        {
            try
            {
                return (bool)gv;
            }
            catch
            {
                byte[] d = gv?.Value ?? Array.Empty<byte>();
                return d.Length > 0 && (d[0] & 0x01) != 0;
            }
        }

        /// <summary>DPT 2.x: bit0=控制位, bit1=值</summary>
        private static string DecodeDpt2(byte[] data)
        {
            byte b = data.Length > 0 ? data[0] : (byte)0;
            int control = b & 0x01;
            int val = (b >> 1) & 0x01;
            return $"Control {(control == 1 ? "On" : "Off")}, Value {(val == 1 ? "On" : "Off")}";
        }

        /// <summary>DPT 3.x: bit3=方向(0增1减), bit0-2=步数, 步数0=停止</summary>
        private static string DecodeDpt3(byte[] data, bool isBlinds)
        {
            byte b = data.Length > 0 ? data[0] : (byte)0;
            int direction = (b >> 3) & 0x01;
            int steps = b & 0x07;
            if (steps == 0) return "Stop";
            string action = isBlinds ? "Blinds" : "Dim";
            return direction == 0 ? $"{action} Up {steps}" : $"{action} Down {steps}";
        }

        /// <summary>DPT 10: byte0=时(0-23), byte1=分, byte2=秒 → HH:mm:ss</summary>
        private static string DecodeDpt10(byte[] data)
        {
            if (data.Length < 3) return ToHex(data);
            int hour = data[0] & 0x1F;
            int minute = data[1] & 0x3F;
            int second = data[2] & 0x3F;
            return $"{hour:D2}:{minute:D2}:{second:D2}";
        }

        /// <summary>DPT 11: byte0=日, byte1=月, byte2=年(0-99) → yyyy-MM-dd</summary>
        private static string DecodeDpt11(byte[] data)
        {
            if (data.Length < 3) return ToHex(data);
            int day = data[0] & 0x1F;
            int month = data[1] & 0x0F;
            int year = data[2] & 0x7F;
            int fullYear = year >= 90 ? 1900 + year : 2000 + year;
            return $"{fullYear:D4}-{month:D2}-{day:D2}";
        }

        /// <summary>DPT 16: 14 字节 ASCII 字符串，去尾部 \0</summary>
        private static string DecodeDpt16(byte[] data)
        {
            if (data == null || data.Length == 0) return "";
            int len = Math.Min(data.Length, 14);
            string s = Encoding.ASCII.GetString(data, 0, len);
            return s.TrimEnd('\0').TrimEnd();
        }

        /// <summary>DPT 19: 8 字节日期时间（简化解码）</summary>
        private static string DecodeDpt19(byte[] data)
        {
            if (data.Length < 8) return ToHex(data);
            try
            {
                int year = 1900 + data[0];
                int month = data[1] & 0x0F;
                int day = data[2] & 0x1F;
                int hour = data[4] & 0x1F;
                int minute = data[5] & 0x3F;
                int second = data[6] & 0x3F;
                return $"{year:D4}-{month:D2}-{day:D2} {hour:D2}:{minute:D2}:{second:D2}";
            }
            catch
            {
                return ToHex(data);
            }
        }

        /// <summary>DPT 232: byte0=R, byte1=G, byte2=B → RGB(R,G,B)</summary>
        private static string DecodeDpt232(byte[] data)
        {
            if (data.Length < 3) return ToHex(data);
            return $"RGB({data[0]},{data[1]},{data[2]})";
        }

        // ===================== EIS5 (DPT 9) 编解码 =====================

        /// <summary>解码 DPT 9.x 两字节浮点数（EIS5 格式，大端）</summary>
        public static double DecodeEis5(byte[] data)
        {
            if (data == null || data.Length < 2) return 0;
            int raw = (data[0] << 8) | data[1];
            int mantissa = raw & 0x07FF;       // 11-bit 无符号尾数幅值
            int exponent = (raw >> 11) & 0x000F; // 4-bit 无符号指数
            // sign-magnitude：bit 15 = 符号位（0正1负）
            if ((raw & 0x8000) != 0)
                mantissa = -mantissa;
            return (double)mantissa * Math.Pow(2, exponent) / 100.0;
        }

        /// <summary>编码 DPT 9.x 两字节浮点数（EIS5 格式，大端）</summary>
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
            // sign-magnitude：尾数始终为正幅值，符号位单独处理
            int mantissa = (int)Math.Round(Math.Abs(v) / Math.Pow(2, exponent));
            int signBit = v < 0 ? 0x8000 : 0;
            short val = (short)(signBit | (exponent << 11) | (mantissa & 0x07FF));
            byte b1 = (byte)((val >> 8) & 0xFF); // MSB first (big-endian)
            byte b2 = (byte)(val & 0xFF);
            return new byte[] { b1, b2 };
        }

        // ===================== 编码入口 =====================

        /// <summary>
        /// 根据 DPT 类型编码值为 GroupValue。
        /// dptType 格式如 "DPT 9.001 (Temperature)"，用 StartsWith 匹配（兼容大小写）。
        /// </summary>
        /// <param name="value">输入值（通常为字符串）</param>
        /// <param name="dptType">DPT 类型字符串</param>
        /// <returns>编码后的 GroupValue</returns>
        public static GroupValue Encode(object value, string dptType)
        {
            string dpt = (dptType ?? "").Trim();
            string strVal = value?.ToString()?.Trim() ?? "";

            try
            {
                // DPT 1.x — 1-bit 开关/启动
                if (HintIs(dpt, "DPT 1."))
                {
                    bool b = ParseBool(strVal);
                    return new GroupValue(b);
                }

                // DPT 2.x — 2-bit 控制
                if (HintIs(dpt, "DPT 2."))
                {
                    byte b = ParseDpt2(strVal);
                    return new GroupValue(b, 2);
                }

                // DPT 3.x — 4-bit 调光/百叶窗
                if (HintIs(dpt, "DPT 3."))
                {
                    byte b = ParseDpt3(strVal);
                    return new GroupValue(b, 4);
                }

                // DPT 5.001 — 百分比 0-100 → 0-255 映射
                if (HintIs(dpt, "DPT 5.001"))
                {
                    double pct = ParseDouble(strVal, 0);
                    pct = Math.Max(0, Math.Min(100, pct));
                    return new GroupValue((byte)Math.Round(pct * 255.0 / 100.0));
                }

                // DPT 5.010 — 计数 0-255
                if (HintIs(dpt, "DPT 5.010") || HintIs(dpt, "DPT 5."))
                {
                    byte b = ParseByte(strVal, 0);
                    return new GroupValue(b);
                }

                // DPT 6.x — 8-bit 有符号 (-128~127)
                if (HintIs(dpt, "DPT 6."))
                {
                    int n = ParseInt(strVal, 0);
                    n = Math.Max(-128, Math.Min(127, n));
                    return new GroupValue((byte)(sbyte)n);
                }

                // DPT 7.x — 16-bit 无符号 (大端)
                if (HintIs(dpt, "DPT 7."))
                {
                    int n = ParseInt(strVal, 0);
                    n = Math.Max(0, Math.Min(65535, n));
                    return new GroupValue(new byte[] { (byte)(n >> 8), (byte)(n & 0xFF) });
                }

                // DPT 9.x — 16-bit EIS5 浮点
                if (HintIs(dpt, "DPT 9."))
                {
                    double val = ParseDouble(strVal, 0);
                    return new GroupValue(EncodeEis5(val));
                }

                // DPT 10.x — 时间 "HH:mm:ss" → 3 字节
                if (HintIs(dpt, "DPT 10."))
                {
                    return new GroupValue(EncodeDpt10(strVal));
                }

                // DPT 11.x — 日期 "yyyy-MM-dd" → 3 字节
                if (HintIs(dpt, "DPT 11."))
                {
                    return new GroupValue(EncodeDpt11(strVal));
                }

                // DPT 12.x — 32-bit 无符号 (大端)
                if (HintIs(dpt, "DPT 12."))
                {
                    ulong n = ParseULong(strVal, 0);
                    return new GroupValue(new byte[]
                    {
                        (byte)((n >> 24) & 0xFF),
                        (byte)((n >> 16) & 0xFF),
                        (byte)((n >> 8) & 0xFF),
                        (byte)(n & 0xFF)
                    });
                }

                // DPT 13.x — 32-bit 有符号 (大端)
                if (HintIs(dpt, "DPT 13."))
                {
                    long n = ParseLong(strVal, 0);
                    return new GroupValue(new byte[]
                    {
                        (byte)((n >> 24) & 0xFF),
                        (byte)((n >> 16) & 0xFF),
                        (byte)((n >> 8) & 0xFF),
                        (byte)(n & 0xFF)
                    });
                }

                // DPT 14.x — 32-bit IEEE754 浮点 (大端)
                if (HintIs(dpt, "DPT 14."))
                {
                    double val = ParseDouble(strVal, 0);
                    int raw = BitConverter.SingleToInt32Bits((float)val);
                    return new GroupValue(new byte[]
                    {
                        (byte)((raw >> 24) & 0xFF),
                        (byte)((raw >> 16) & 0xFF),
                        (byte)((raw >> 8) & 0xFF),
                        (byte)(raw & 0xFF)
                    });
                }

                // DPT 16.x — 14 字节 ASCII 字符串
                if (HintIs(dpt, "DPT 16."))
                {
                    return new GroupValue(EncodeDpt16(strVal));
                }

                // DPT 17.x — 场景号 0-63
                if (HintIs(dpt, "DPT 17."))
                {
                    byte n = ParseByte(strVal, 0);
                    return new GroupValue(n);
                }

                // DPT 19.x — 8 字节日期时间
                if (HintIs(dpt, "DPT 19."))
                {
                    return new GroupValue(EncodeDpt19(strVal));
                }

                // DPT 20.x — HVAC 模式 (1 字节)
                if (HintIs(dpt, "DPT 20."))
                {
                    byte n = ParseHvacMode(strVal);
                    return new GroupValue(n);
                }

                // DPT 232.x — RGB "R,G,B" → 3 字节
                if (HintIs(dpt, "DPT 232."))
                {
                    return new GroupValue(EncodeDpt232(strVal));
                }
            }
            catch
            {
                // 编码异常，走兜底
            }

            // 兜底：尝试 byte / HEX / bool 解析
            return EncodeFallback(strVal);
        }

        // ===================== 编码辅助方法 =====================

        /// <summary>DPT 10: "HH:mm:ss" → byte[3] {hour, minute, second}</summary>
        private static byte[] EncodeDpt10(string strVal)
        {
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

        /// <summary>DPT 11: "yyyy-MM-dd" → byte[3] {day, month, year-1900}</summary>
        private static byte[] EncodeDpt11(string strVal)
        {
            DateTime dt;
            if (DateTime.TryParseExact(strVal, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out dt))
            {
                // 成功解析
            }
            else if (!DateTime.TryParse(strVal, out dt))
            {
                dt = DateTime.Today;
            }

            int year = dt.Year - 1900;
            return new byte[]
            {
                (byte)(dt.Day & 0x1F),
                (byte)(dt.Month & 0x0F),
                (byte)(year & 0x7F)
            };
        }

        /// <summary>DPT 16: ASCII 字符串补齐/截断到 14 字节</summary>
        private static byte[] EncodeDpt16(string strVal)
        {
            byte[] bytes = new byte[14];
            byte[] src = Encoding.ASCII.GetBytes(strVal);
            int len = Math.Min(src.Length, 14);
            Array.Copy(src, bytes, len);
            // 剩余部分保持 0x00
            return bytes;
        }

        /// <summary>DPT 19: 日期时间 → 8 字节（简化）</summary>
        private static byte[] EncodeDpt19(string strVal)
        {
            DateTime dt = DateTime.TryParse(strVal, out var parsed) ? parsed : DateTime.Now;
            return new byte[]
            {
                (byte)((dt.Year - 1900) & 0xFF),
                (byte)(dt.Month & 0x0F),
                (byte)(dt.Day & 0x1F),
                0, // day of week (0=no day)
                (byte)(dt.Hour & 0x1F),
                (byte)(dt.Minute & 0x3F),
                (byte)(dt.Second & 0x3F),
                0  // flags
            };
        }

        /// <summary>DPT 232: "R,G,B" 或 "#RRGGBB" → byte[3]</summary>
        private static byte[] EncodeDpt232(string strVal)
        {
            // 尝试 "R,G,B" 格式
            string[] parts = strVal.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 3 &&
                byte.TryParse(parts[0], out byte r) &&
                byte.TryParse(parts[1], out byte g) &&
                byte.TryParse(parts[2], out byte b))
            {
                return new byte[] { r, g, b };
            }

            // 尝试 HEX "0xRRGGBB" 或 "#RRGGBB"
            string hex = strVal.Replace("0x", "").Replace("#", "").Trim();
            if (hex.Length == 6)
            {
                return new byte[]
                {
                    Convert.ToByte(hex.Substring(0, 2), 16),
                    Convert.ToByte(hex.Substring(2, 2), 16),
                    Convert.ToByte(hex.Substring(4, 2), 16)
                };
            }

            return new byte[] { 0, 0, 0 };
        }

        /// <summary>解析 DPT 2.x 输入："control value" 或直接 byte</summary>
        private static byte ParseDpt2(string strVal)
        {
            string[] parts = strVal.ToLowerInvariant().Split(new[] { ' ', ',' },
                StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                int control = ParseBoolInt(parts[0]);
                int val = ParseBoolInt(parts[1]);
                return (byte)((val << 1) | control);
            }
            if (byte.TryParse(strVal, out byte b)) return b;
            return 0;
        }

        /// <summary>解析 DPT 3.x 输入："up 3" / "down 3" / "stop" 或直接 byte</summary>
        private static byte ParseDpt3(string strVal)
        {
            string lower = strVal.ToLowerInvariant().Trim();
            if (lower == "stop" || lower == "0") return 0;

            string[] parts = lower.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                int direction = parts[0] == "down" ? 1 : 0;
                if (int.TryParse(parts[1], out int steps))
                {
                    steps = Math.Max(0, Math.Min(7, steps));
                    return (byte)((direction << 3) | steps);
                }
            }
            if (byte.TryParse(strVal, out byte b)) return b;
            return 0;
        }

        /// <summary>解析 DPT 20.x HVAC 模式：按名称或数字</summary>
        private static byte ParseHvacMode(string strVal)
        {
            string lower = strVal.ToLowerInvariant().Trim();
            for (int i = 0; i < HvacModes.Length; i++)
            {
                if (HvacModes[i].ToLowerInvariant().StartsWith(lower))
                    return (byte)i;
            }
            if (byte.TryParse(strVal, out byte b)) return b;
            return 0;
        }

        /// <summary>兜底编码：byte / HEX / bool</summary>
        private static GroupValue EncodeFallback(string strVal)
        {
            // 尝试解析为字节
            if (byte.TryParse(strVal, out byte b))
                return new GroupValue(b);

            // 尝试解析 HEX 字符串 "0x..."
            if (strVal.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                string hexStr = strVal.Substring(2).Replace(" ", "");
                var bytes = new System.Collections.Generic.List<byte>();
                for (int i = 0; i + 1 < hexStr.Length; i += 2)
                    bytes.Add(Convert.ToByte(hexStr.Substring(i, 2), 16));
                if (bytes.Count > 0)
                    return new GroupValue(bytes.ToArray());
            }

            // 尝试布尔
            bool b2 = ParseBool(strVal);
            return new GroupValue(b2);
        }

        // ===================== 大端读取辅助 =====================

        private static ushort ReadUInt16BigEndian(byte[] data, int offset = 0)
        {
            if (data == null || data.Length < offset + 2) return 0;
            return (ushort)((data[offset] << 8) | data[offset + 1]);
        }

        private static int ReadInt32BigEndian(byte[] data, int offset = 0)
        {
            if (data == null || data.Length < offset + 4) return 0;
            return (data[offset] << 24) | (data[offset + 1] << 16) |
                   (data[offset + 2] << 8) | data[offset + 3];
        }

        private static uint ReadUInt32BigEndian(byte[] data, int offset = 0)
        {
            return (uint)ReadInt32BigEndian(data, offset);
        }

        // ===================== 通用解析辅助 =====================

        private static bool HintIs(string hint, string prefix)
        {
            if (string.IsNullOrEmpty(hint)) return false;
            return hint.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        private static bool ParseBool(string strVal)
        {
            return strVal.Equals("1", StringComparison.OrdinalIgnoreCase) ||
                   strVal.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                   strVal.Equals("on", StringComparison.OrdinalIgnoreCase);
        }

        private static int ParseBoolInt(string strVal)
        {
            return ParseBool(strVal) ? 1 : 0;
        }

        private static byte ParseByte(string strVal, byte defaultValue)
        {
            return byte.TryParse(strVal, out byte b) ? b : defaultValue;
        }

        private static int ParseInt(string strVal, int defaultValue)
        {
            return int.TryParse(strVal, out int n) ? n : defaultValue;
        }

        private static long ParseLong(string strVal, long defaultValue)
        {
            return long.TryParse(strVal, out long n) ? n : defaultValue;
        }

        private static ulong ParseULong(string strVal, ulong defaultValue)
        {
            return ulong.TryParse(strVal, out ulong n) ? n : defaultValue;
        }

        private static double ParseDouble(string strVal, double defaultValue)
        {
            return double.TryParse(strVal, out double d) ? d : defaultValue;
        }

        /// <summary>字节数组转 HEX 字符串（空格分隔）</summary>
        private static string ToHex(byte[] data)
        {
            if (data == null || data.Length == 0) return "";
            return BitConverter.ToString(data).Replace("-", " ");
        }
    }
}
