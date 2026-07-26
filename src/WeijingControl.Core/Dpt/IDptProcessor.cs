using System.Collections.Generic;

namespace WeijingControl.Core.Dpt
{
    /// <summary>
    /// DPT 处理器顶层接口 — 提供统一的 DPT 编解码入口。
    /// 内部使用策略模式，将不同 DPT 类型的编解码委托给对应的 IDptHandler。
    /// 所有方法使用 byte[] 而非 Falcon SDK 的 GroupValue，实现与 SDK 解耦。
    /// </summary>
    public interface IDptProcessor
    {
        /// <summary>
        /// 将值编码为 KNX 报文 payload 字节数组。
        /// </summary>
        /// <param name="value">输入值（通常为字符串）</param>
        /// <param name="dptType">DPT 类型字符串，如 "DPT 9.001 (Temperature)" 或 "9.001"</param>
        /// <returns>编码后的字节数组</returns>
        byte[] Encode(object value, string dptType);

        /// <summary>
        /// 将 KNX 报文 payload 解码为可读字符串（带单位）。
        /// 找不到匹配的 handler 时降级为 HEX 显示。
        /// </summary>
        /// <param name="data">原始字节数组</param>
        /// <param name="dptType">DPT 类型字符串</param>
        /// <returns>可读字符串</returns>
        string Decode(byte[] data, string dptType);

        /// <summary>
        /// 将 KNX 报文 payload 解码为原始类型对象（bool/double/int/string 等）。
        /// </summary>
        /// <param name="data">原始字节数组</param>
        /// <param name="dptType">DPT 类型字符串</param>
        /// <returns>原始类型的值</returns>
        object DecodeToObject(byte[] data, string dptType);

        /// <summary>
        /// 获取所有已注册支持的 DPT 类型列表。
        /// </summary>
        /// <returns>已注册 DPT 类型字符串的只读列表</returns>
        IReadOnlyList<string> GetSupportedDpts();
    }
}
