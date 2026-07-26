using System;
using System.ComponentModel;
using Newtonsoft.Json;

namespace KnxDebugger.Models
{
    /// <summary>
    /// 主题 + 品牌持久化设置。
    /// 由 ThemeService 加载/保存到 %LOCALAPPDATA%/WeijingControl/config/branding.json。
    /// </summary>
    public class ThemeSettings : INotifyPropertyChanged
    {
        private string _themeMode = "Light";
        private string _presetKey = "verdant";
        private string _primaryColor = "#0A7E7E";
        private string _secondaryColor = "#7BC96F";
        private string _logoPath = string.Empty;
        private string _brandName = "蔚境智控中控软件";
        private string _productNameOverride = string.Empty;
        private string _footerCopyright = string.Empty;

        /// <summary>主题模式：Light / Dark</summary>
        [JsonProperty("themeMode")]
        public string ThemeMode
        {
            get => _themeMode;
            set { _themeMode = value; OnPropertyChanged(nameof(ThemeMode)); }
        }

        /// <summary>预设色板 key：verdant / ocean / forest / sunset / mono</summary>
        [JsonProperty("presetKey")]
        public string PresetKey
        {
            get => _presetKey;
            set { _presetKey = value; OnPropertyChanged(nameof(PresetKey)); }
        }

        /// <summary>主色（hex）</summary>
        [JsonProperty("primaryColor")]
        public string PrimaryColor
        {
            get => _primaryColor;
            set { _primaryColor = value; OnPropertyChanged(nameof(PrimaryColor)); }
        }

        /// <summary>辅色（hex）</summary>
        [JsonProperty("secondaryColor")]
        public string SecondaryColor
        {
            get => _secondaryColor;
            set { _secondaryColor = value; OnPropertyChanged(nameof(SecondaryColor)); }
        }

        /// <summary>LOGO 文件的绝对路径（若为空则使用内置默认 LOGO）</summary>
        [JsonProperty("logoPath")]
        public string LogoPath
        {
            get => _logoPath;
            set { _logoPath = value; OnPropertyChanged(nameof(LogoPath)); }
        }

        /// <summary>品牌名（显示在标题栏 / 登录页 / 关于对话框）</summary>
        [JsonProperty("brandName")]
        public string BrandName
        {
            get => _brandName;
            set { _brandName = value; OnPropertyChanged(nameof(BrandName)); }
        }

        /// <summary>产品名覆盖（可空，用于扩展场景）</summary>
        [JsonProperty("productNameOverride")]
        public string ProductNameOverride
        {
            get => _productNameOverride;
            set { _productNameOverride = value; OnPropertyChanged(nameof(ProductNameOverride)); }
        }

        /// <summary>底部版权文字（可空）</summary>
        [JsonProperty("footerCopyright")]
        public string FooterCopyright
        {
            get => _footerCopyright;
            set { _footerCopyright = value; OnPropertyChanged(nameof(FooterCopyright)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
