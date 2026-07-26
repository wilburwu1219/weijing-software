using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KnxDebugger.Models;
using Newtonsoft.Json;

namespace KnxDebugger.Services
{
    /// <summary>
    /// 主题服务 —— 加载/保存 branding.json，热切换资源字典，管理 LOGO 与品牌名。
    /// </summary>
    public class ThemeService
    {
        private const string LightSource = "pack://application:,,,/Resources/Theme.Light.xaml";
        private const string DarkSource = "pack://application:,,,/Resources/Theme.Dark.xaml";

        /// <summary>当前主题设置</summary>
        public ThemeSettings Current { get; private set; } = new ThemeSettings();

        /// <summary>主题变化事件（切换主题 / LOGO / 品牌名时触发）</summary>
        public event Action ThemeChanged;

        // ===================== 加载 / 保存 =====================

        /// <summary>
        /// 应用启动时调用：加载 branding.json（若不存在则用默认值），并把主题字典挂到 Application.Resources。
        /// </summary>
        public void ApplyInitial()
        {
            LoadInternal();
            ApplyCurrentToApp();
        }

        /// <summary>加载 branding.json 到 Current（内存态，不刷新 UI）</summary>
        private void LoadInternal()
        {
            try
            {
                if (File.Exists(ConfigPaths.BrandingJson))
                {
                    string json = File.ReadAllText(ConfigPaths.BrandingJson, Encoding.UTF8);
                    var settings = JsonConvert.DeserializeObject<ThemeSettings>(json);
                    if (settings != null)
                    {
                        Current = settings;
                        if (string.IsNullOrEmpty(Current.BrandName))
                            Current.BrandName = "蔚境智控中控软件";
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                App.WriteLog($"[ThemeService.Load] {ex.Message}");
            }
            Current = new ThemeSettings();
        }

        /// <summary>保存 Current 到 branding.json</summary>
        public void Save()
        {
            try
            {
                Directory.CreateDirectory(ConfigPaths.ConfigDir);
                string json = JsonConvert.SerializeObject(Current, Formatting.Indented);
                File.WriteAllText(ConfigPaths.BrandingJson, json, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                App.WriteLog($"[ThemeService.Save] {ex.Message}");
            }
        }

        // ===================== 主题切换 =====================

        /// <summary>切换深浅主题（"Light" / "Dark"）</summary>
        public void SwitchMode(string mode)
        {
            if (mode != "Light" && mode != "Dark") mode = "Light";
            Current.ThemeMode = mode;
            ApplyCurrentToApp();
            Save();
            ThemeChanged?.Invoke();
        }

        /// <summary>切换预设色板（本次实现仅记录 key + 更新 Primary/Secondary 到 Current，不改字典）</summary>
        public void SwitchPreset(string presetKey)
        {
            if (string.IsNullOrEmpty(presetKey)) return;
            Current.PresetKey = presetKey;

            // 简单的预设色板映射
            switch (presetKey)
            {
                case "verdant":
                    Current.PrimaryColor = "#0A7E7E";
                    Current.SecondaryColor = "#7BC96F";
                    break;
                case "ocean":
                    Current.PrimaryColor = "#1D6FA5";
                    Current.SecondaryColor = "#5FBFD6";
                    break;
                case "forest":
                    Current.PrimaryColor = "#2E7D5B";
                    Current.SecondaryColor = "#A3D977";
                    break;
                case "sunset":
                    Current.PrimaryColor = "#C25A3E";
                    Current.SecondaryColor = "#E8B84C";
                    break;
                case "mono":
                    Current.PrimaryColor = "#4A5A66";
                    Current.SecondaryColor = "#8B9AA5";
                    break;
                default:
                    break;
            }
            ApplyPrimaryColorOverride();
            Save();
            ThemeChanged?.Invoke();
        }

        /// <summary>
        /// 设置 LOGO 路径 —— 若 sourcePath 是应用外的绝对路径，会复制一份到 %LOCALAPPDATA%/WeijingControl/assets/。
        /// 传空字符串 → 清除 LOGO。
        /// </summary>
        public void SetLogoPath(string sourcePath)
        {
            if (string.IsNullOrWhiteSpace(sourcePath))
            {
                Current.LogoPath = string.Empty;
                ApplyLogoToApp();
                Save();
                ThemeChanged?.Invoke();
                return;
            }

            try
            {
                if (!File.Exists(sourcePath))
                    return;

                Directory.CreateDirectory(ConfigPaths.AssetsDir);
                string ext = Path.GetExtension(sourcePath);
                if (string.IsNullOrEmpty(ext)) ext = ".png";
                string targetPath = Path.Combine(ConfigPaths.AssetsDir, "logo" + ext.ToLowerInvariant());

                // 先删除可能的旧 logo.* 冗余
                foreach (var f in Directory.GetFiles(ConfigPaths.AssetsDir, "logo.*"))
                {
                    try { File.Delete(f); } catch { }
                }

                File.Copy(sourcePath, targetPath, overwrite: true);
                Current.LogoPath = targetPath;
                ApplyLogoToApp();
                Save();
                ThemeChanged?.Invoke();
            }
            catch (Exception ex)
            {
                App.WriteLog($"[ThemeService.SetLogoPath] {ex.Message}");
            }
        }

        /// <summary>设置品牌名（App.Title）</summary>
        public void SetBrandName(string brandName)
        {
            if (string.IsNullOrWhiteSpace(brandName))
                brandName = "蔚境智控中控软件";

            Current.BrandName = brandName;
            ApplyBrandNameToApp();
            Save();
            ThemeChanged?.Invoke();
        }

        // ===================== 内部 —— 把 Current 写到 Application.Resources =====================

        /// <summary>
        /// 把当前主题字典 + LOGO + 品牌名一次性推到 Application.Resources。
        /// </summary>
        private void ApplyCurrentToApp()
        {
            if (Application.Current == null) return;

            // 1. 主题字典
            var app = Application.Current;
            var dicts = app.Resources.MergedDictionaries;

            // 先移除旧的主题字典（Source 里含 "Theme.Light" 或 "Theme.Dark"）
            for (int i = dicts.Count - 1; i >= 0; i--)
            {
                string src = dicts[i].Source?.OriginalString ?? "";
                if (src.Contains("Theme.Light.xaml") || src.Contains("Theme.Dark.xaml"))
                {
                    dicts.RemoveAt(i);
                }
            }

            // 加载新字典并追加
            string newSource = Current.ThemeMode == "Dark" ? DarkSource : LightSource;
            var newDict = new ResourceDictionary { Source = new Uri(newSource, UriKind.Absolute) };
            dicts.Add(newDict);

            // 2. 品牌名 & LOGO 覆盖到顶层资源
            ApplyBrandNameToApp();
            ApplyLogoToApp();
            ApplyPrimaryColorOverride();
        }

        /// <summary>把 Current.BrandName 覆盖到 Application.Resources["App.Title"]</summary>
        private void ApplyBrandNameToApp()
        {
            if (Application.Current == null) return;
            string title = string.IsNullOrWhiteSpace(Current.BrandName) ? "蔚境智控中控软件" : Current.BrandName;
            Application.Current.Resources["App.Title"] = title;
        }

        /// <summary>把 Current.LogoPath 转成 BitmapImage 覆盖到 Application.Resources["Brand.LogoPath"]</summary>
        private void ApplyLogoToApp()
        {
            if (Application.Current == null) return;
            try
            {
                if (!string.IsNullOrEmpty(Current.LogoPath) && File.Exists(Current.LogoPath))
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(Current.LogoPath, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    Application.Current.Resources["Brand.LogoPath"] = bmp;
                }
                else
                {
                    // 无 LOGO —— 用空字符串占位，让 Image.Source 转换失败时不报错
                    Application.Current.Resources["Brand.LogoPath"] = string.Empty;
                }
            }
            catch (Exception ex)
            {
                App.WriteLog($"[ThemeService.ApplyLogo] {ex.Message}");
                Application.Current.Resources["Brand.LogoPath"] = string.Empty;
            }
        }

        /// <summary>若预设色不为默认，则用 Current.PrimaryColor 覆盖 Brand.Primary 画刷</summary>
        private void ApplyPrimaryColorOverride()
        {
            if (Application.Current == null) return;
            try
            {
                if (!string.IsNullOrEmpty(Current.PrimaryColor))
                {
                    var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Current.PrimaryColor));
                    brush.Freeze();
                    Application.Current.Resources["Brand.Primary"] = brush;
                }
                if (!string.IsNullOrEmpty(Current.SecondaryColor))
                {
                    var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Current.SecondaryColor));
                    brush.Freeze();
                    Application.Current.Resources["Brand.Secondary"] = brush;
                }
            }
            catch (Exception ex)
            {
                App.WriteLog($"[ThemeService.PrimaryOverride] {ex.Message}");
            }
        }
    }
}
