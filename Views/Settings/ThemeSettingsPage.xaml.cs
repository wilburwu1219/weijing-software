using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Services;

namespace KnxDebugger.Views.Settings
{
    /// <summary>
    /// 主题设置 UserControl —— 深浅模式 + 预设色板。
    /// </summary>
    public partial class ThemeSettingsPage : UserControl
    {
        private readonly ThemeService _theme;
        private bool _suppressEvents = false;

        public ThemeSettingsPage(ThemeService themeService)
        {
            _theme = themeService ?? new ThemeService();
            InitializeComponent();

            Loaded += (s, e) => RefreshFromTheme();
        }

        private void RefreshFromTheme()
        {
            _suppressEvents = true;
            try
            {
                if (_theme.Current.ThemeMode == "Dark")
                    rbDark.IsChecked = true;
                else
                    rbLight.IsChecked = true;
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private void RbLight_Checked(object sender, RoutedEventArgs e)
        {
            if (_suppressEvents) return;
            _theme.SwitchMode("Light");
        }

        private void RbDark_Checked(object sender, RoutedEventArgs e)
        {
            if (_suppressEvents) return;
            _theme.SwitchMode("Dark");
        }

        private void BtnPreset_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            string preset = btn.Tag?.ToString() ?? "";
            if (string.IsNullOrEmpty(preset)) return;
            _theme.SwitchPreset(preset);
        }
    }
}
