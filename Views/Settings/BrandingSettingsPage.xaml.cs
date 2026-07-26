using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using KnxDebugger.Services;
using Microsoft.Win32;

namespace KnxDebugger.Views.Settings
{
    /// <summary>
    /// 品牌与 LOGO 设置 UserControl。
    /// </summary>
    public partial class BrandingSettingsPage : UserControl
    {
        private readonly ThemeService _theme;

        public BrandingSettingsPage(ThemeService themeService)
        {
            _theme = themeService ?? new ThemeService();
            InitializeComponent();

            Loaded += (s, e) => Refresh();
        }

        private void Refresh()
        {
            txtBrandName.Text = _theme.Current.BrandName ?? string.Empty;
            try
            {
                if (!string.IsNullOrEmpty(_theme.Current.LogoPath) && File.Exists(_theme.Current.LogoPath))
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(_theme.Current.LogoPath, UriKind.Absolute);
                    bmp.EndInit();
                    imgLogo.Source = bmp;
                }
                else
                {
                    imgLogo.Source = null;
                }
            }
            catch (Exception ex)
            {
                App.WriteLog($"[BrandingSettingsPage.Refresh] {ex.Message}");
            }
        }

        private void BtnSaveName_Click(object sender, RoutedEventArgs e)
        {
            _theme.SetBrandName(txtBrandName.Text?.Trim() ?? string.Empty);
            txtTip.Text = Loc.Get("Brand.SavedTip");
        }

        private void BtnUpload_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Filter = "图片文件|*.png;*.jpg;*.jpeg|所有文件|*.*"
            };
            if (dlg.ShowDialog() == true)
            {
                _theme.SetLogoPath(dlg.FileName);
                Refresh();
                txtTip.Text = Loc.Get("Brand.SavedTip");
            }
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            _theme.SetLogoPath(string.Empty);
            Refresh();
            txtTip.Text = Loc.Get("Brand.SavedTip");
        }
    }
}
