using System.Threading.Tasks;
using WeijingControl.Core.Models;

namespace WeijingControl.Core.Ets
{
    /// <summary>
    /// ETS 项目文件解析器接口 — 统一不同格式（.knxproj / .knxkeys）的解析入口。
    /// 实现类包括 KnxprojParser（明文组地址 + 建筑结构）和 KnxkeysParser（加密密钥 + 组地址）。
    /// </summary>
    public interface IEtsParser
    {
        /// <summary>
        /// 支持的文件扩展名列表（如 ".knxproj"、".knxkeys"）。
        /// </summary>
        string[] SupportedExtensions { get; }

        /// <summary>
        /// 检测指定文件是否可被当前解析器处理。
        /// 通常基于文件扩展名和内部结构签名判断。
        /// </summary>
        /// <param name="filePath">文件绝对路径。</param>
        /// <returns>可解析返回 true。</returns>
        bool CanParse(string filePath);

        /// <summary>
        /// 异步解析 ETS 项目文件，返回结构化的项目数据。
        /// </summary>
        /// <param name="filePath">文件绝对路径。</param>
        /// <returns>解析后的 EtsProjectData 对象。</returns>
        /// <exception cref="System.IO.FileNotFoundException">文件不存在。</exception>
        /// <exception cref="System.InvalidOperationException">文件格式不正确或解析失败。</exception>
        Task<EtsProjectData> ParseAsync(string filePath);
    }
}
