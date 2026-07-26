using System.Text.RegularExpressions;

namespace WeijingControl.Core.Dpt.Handlers
{
    /// <summary>
    /// 单个 DPT 类型处理器接口 — 策略模式中的具体策略。
    /// 每个 handler 负责一种 DPT 类型（或一组共享编码格式的子类型）的编解码。
    /// </summary>
    public interface IDptHandler
    {
        /// <summary>DPT 类型标识（短格式，如 "1.001"、"9.001"）</summary>
        string DptType { get; }

        /// <summary>
        /// 判断当前 handler 是否能处理指定的 DPT 类型。
        /// 支持模糊匹配：从 "DPT 9.001 (Temperature)" 中提取 "9.001" 并比较。
        /// </summary>
        /// <param name="dptType">DPT 类型字符串</param>
        /// <returns>是否能处理</returns>
        bool CanHandle(string dptType);

        /// <summary>
        /// 将值编码为 KNX 报文 payload 字节数组。
        /// </summary>
        /// <param name="value">输入值（通常为字符串）</param>
        /// <returns>编码后的字节数组</returns>
        byte[] Encode(object value);

        /// <summary>
        /// 将 KNX 报文 payload 解码为可读字符串（带单位）。
        /// </summary>
        /// <param name="data">原始字节数组</param>
        /// <returns>可读字符串</returns>
        string Decode(byte[] data);

        /// <summary>
        /// 将 KNX 报文 payload 解码为原始类型对象。
        /// </summary>
        /// <param name="data">原始字节数组</param>
        /// <returns>原始类型的值</returns>
        object DecodeToObject(byte[] data);
    }

    /// <summary>
    /// DPT Handler 基类 — 提供通用的 DPT 类型提取和匹配辅助方法。
    /// </summary>
    public abstract class DptHandlerBase : IDptHandler
    {
        /// <summary>匹配 DPT 数字部分的正则表达式（如 "9.001"）</summary>
        private static readonly Regex DptCodeRegex = new Regex(@"(\d+\.\d+)", RegexOptions.Compiled);

        /// <inheritdoc/>
        public abstract string DptType { get; }

        /// <inheritdoc/>
        public abstract bool CanHandle(string dptType);

        /// <inheritdoc/>
        public abstract byte[] Encode(object value);

        /// <inheritdoc/>
        public abstract string Decode(byte[] data);

        /// <inheritdoc/>
        public abstract object DecodeToObject(byte[] data);

        /// <summary>
        /// 从 DPT 类型字符串中提取数字代码。
        /// "DPT 9.001 (Temperature)" → "9.001"
        /// "9.001" → "9.001"
        /// </summary>
        /// <param name="dptType">DPT 类型字符串</param>
        /// <returns>数字代码，如 "9.001"；无法提取时返回空字符串</returns>
        protected static string ExtractDptCode(string dptType)
        {
            if (string.IsNullOrWhiteSpace(dptType))
                return string.Empty;

            var match = DptCodeRegex.Match(dptType);
            return match.Success ? match.Groups[1].Value : string.Empty;
        }

        /// <summary>
        /// 获取 DPT 主类型前缀（如 "9."）。
        /// </summary>
        protected static string GetMajorPrefix(string dptCode)
        {
            int dotIndex = dptCode.IndexOf('.');
            return dotIndex > 0 ? dptCode.Substring(0, dotIndex + 1) : dptCode;
        }

        /// <summary>
        /// 字节数组转 HEX 字符串（空格分隔大写）。
        /// </summary>
        protected static string ToHex(byte[] data)
        {
            if (data == null || data.Length == 0) return "";
            return BitConverter.ToString(data).Replace("-", " ");
        }
    }
}
