using System;
using System.Globalization;

namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 11.001 (Date) — 日期 handler。
    /// 编码：DateTime/"yyyy-MM-dd" → 3 字节 {day, month, year-1900}
    /// 解码："YYYY-MM-DD"
    /// </summary>
    public class Dpt11DateHandler : DptHandlerBase
    {
        /// <inheritdoc/>
        public override string DptType => "11.001";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            return GetMajorPrefix(ExtractDptCode(dptType)) == "11.";
        }

        /// <inheritdoc/>
        public override byte[] Encode(object value)
        {
            string strVal = value?.ToString() ?? "";
            DateTime dt;

            if (DateTime.TryParseExact(strVal, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out dt))
            {
                // 精确格式解析成功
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

        /// <inheritdoc/>
        public override string Decode(byte[] data)
        {
            if (data == null || data.Length < 3) return ToHex(data ?? Array.Empty<byte>());
            int day = data[0] & 0x1F;
            int month = data[1] & 0x0F;
            int year = data[2] & 0x7F;
            int fullYear = year >= 90 ? 1900 + year : 2000 + year;
            return $"{fullYear:D4}-{month:D2}-{day:D2}";
        }

        /// <inheritdoc/>
        public override object DecodeToObject(byte[] data)
        {
            if (data == null || data.Length < 3) return DateTime.Today;
            int day = data[0] & 0x1F;
            int month = data[1] & 0x0F;
            int year = data[2] & 0x7F;
            int fullYear = year >= 90 ? 1900 + year : 2000 + year;
            try
            {
                return new DateTime(fullYear, month, day);
            }
            catch
            {
                return DateTime.Today;
            }
        }
    }
}
