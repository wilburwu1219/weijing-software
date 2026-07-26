using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Markup;

namespace KnxDebugger.Services
{
    /// <summary>
    /// 本地化辅助类 — 提供代码侧的字符串本地化查询与运行时语言切换。
    /// XAML 端通过 DynamicResource 自动刷新；代码端通过内部缓存字典实现线程安全查询。
    /// </summary>
    public static class Loc
    {
        /// <summary>中文语言标识</summary>
        public const string ZH_CN = "zh-CN";

        /// <summary>英文语言标识</summary>
        public const string EN_US = "en-US";

        /// <summary>当前语言</summary>
        public static string Current { get; private set; } = ZH_CN;

        /// <summary>
        /// 代码侧字符串缓存（volatile 引用 + copy-on-write 保证线程安全读取）。
        /// 由 SetLanguage 填充，供后台线程（KnxService / ExecutionEngine）安全调用。
        /// </summary>
        private static volatile Dictionary<string, string> _strings =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// 根据资源 key 获取本地化字符串。
        /// 优先查缓存（线程安全），其次查 Application 资源，最后返回 key 本身作为兜底。
        /// </summary>
        /// <param name="key">资源 key，如 "Status.Connected"</param>
        /// <returns>本地化字符串；找不到时返回 key 本身</returns>
        public static string Get(string key)
        {
            var local = _strings;
            if (local != null && local.TryGetValue(key, out string cached))
                return cached;

            // 回退到 Application 资源（UI 线程安全）
            if (Application.Current?.TryFindResource(key) is string rs)
                return rs;

            return key; // 兜底：返回 key 本身，便于排查
        }

        /// <summary>
        /// 获取带格式化参数的本地化字符串。
        /// 资源值中使用 {0}、{1} 等占位符。
        /// </summary>
        /// <param name="key">资源 key</param>
        /// <param name="args">格式化参数</param>
        /// <returns>格式化后的本地化字符串</returns>
        public static string GetText(string key, params object[] args)
        {
            string s = Get(key);
            return args.Length > 0 ? string.Format(s, args) : s;
        }

        /// <summary>
        /// 切换运行时语言。替换 Application.MergedDictionaries 中的语言字典（XAML 端 DynamicResource 自动刷新），
        /// 同时重建代码侧缓存字典（保证后台线程读取到新语言的字符串）。
        /// </summary>
        /// <param name="lang">语言标识："zh-CN" 或 "en-US"</param>
        public static void SetLanguage(string lang)
        {
            if (lang != ZH_CN && lang != EN_US)
                lang = ZH_CN;

            Current = lang;

            // 资源字典以 Resource Build Action 嵌入程序集（原始 xaml），用 XamlReader 加载。
            // 不能用 ResourceDictionary.Source + pack URI，因为 Resource（非 Page）类型
            // 的 xaml 不是预编译 baml，Source 解析会失败。
            var uri = new Uri($"pack://application:,,,/Resources/Strings.{lang}.xaml", UriKind.Absolute);
            var streamInfo = Application.GetResourceStream(uri);
            ResourceDictionary newDict;
            using (var stream = streamInfo.Stream)
            {
                newDict = (ResourceDictionary)XamlReader.Load(stream);
            }

            // 从新字典构建代码侧缓存（copy-on-write：新字典替换旧引用，读侧无锁）
            var newCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var key in newDict.Keys)
            {
                if (newDict[key] is string s)
                    newCache[key.ToString()] = s;
            }
            _strings = newCache; // 原子引用交换

            // 替换 Application.MergedDictionaries 中的 Strings.* 字典
            var dicts = Application.Current.Resources.MergedDictionaries;
            for (int i = dicts.Count - 1; i >= 0; i--)
            {
                string src = dicts[i].Source?.OriginalString ?? "";
                if (src.Contains("Strings."))
                    dicts.RemoveAt(i);
            }
            dicts.Add(newDict);
        }
    }
}
