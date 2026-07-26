namespace KnxDebugger.Views
{
    /// <summary>
    /// 页面语言刷新接口 — 语言切换时由 MainWindow 遍历所有页面调用，
    /// 刷新 DataGrid 列头等无法通过 DynamicResource 自动更新的文字。
    /// </summary>
    public interface IRefreshable
    {
        /// <summary>刷新页面中的代码侧文字（DataGrid 列头、动态生成的控件标签等）</summary>
        void RefreshLanguage();
    }
}
