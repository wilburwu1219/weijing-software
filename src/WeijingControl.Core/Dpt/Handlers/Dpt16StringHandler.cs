using System;
using System.Text;

namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// DPT 16.001 (Character String) — 14 字节 ASCII 字符串 handler。
    /// 编码：string → 14 字节（ASCII 编码，不足补 0x00，超出截断）
    /// 解码：去尾部 \0 的 ASCII 字符串
    /// </summary>
    public class Dpt16StringHandler : DptHandlerBase
    {
        /// <summary>固定长度 14 字节</summary>
        private const int FixedLength = 14;

        /// <inheritdoc/>
        public override string DptType => "16.001";

        /// <inheritdoc/>
        public override bool CanHandle(string dptType)
        {
            return GetMajorPrefix(ExtractDptCode(dptType)) == "16.";
        }

        /// <inheritdoc/>
        public override byte[] Encode(object value)
        {
            string strVal = value?.ToString() ?? "";
            byte[] bytes = new byte[FixedLength];
            byte[] src = Encoding.ASCII.GetBytes(strVal);
            int len = Math.Min(src.Length, FixedLength);
            Array.Copy(src, bytes, len);
            // 剩余部分保持 0x00（null padding）
            return bytes;
        }

        /// <inheritdoc/>
        public override string Decode(byte[] data)
        {
            if (data == null || data.Length == 0) return "";
            int len = Math.Min(data.Length, FixedLength);
            string s = Encoding.ASCII.GetString(data, 0, len);
            return s.TrimEnd('\0').TrimEnd();
        }

        /// <inheritdoc/>
        public override object DecodeToObject(byte[] data)
        {
            return Decode(data);
        }
    }
}
