using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger.Views.Settings
{
    /// <summary>
    /// 授权信息只读展示 UserControl。
    /// </summary>
    public partial class LicenseInfoPage : UserControl
    {
        private readonly AuthService _auth;

        public LicenseInfoPage(AuthService authService)
        {
            _auth = authService;
            InitializeComponent();

            Loaded += (s, e) => Refresh();
        }

        private void Refresh()
        {
            var lic = _auth?.CurrentLicense ?? new License();

            txtLicenseId.Text = string.IsNullOrEmpty(lic.LicenseId) ? "-" : lic.LicenseId;
            txtLicensedTo.Text = string.IsNullOrEmpty(lic.LicensedTo) ? "-" : lic.LicensedTo;

            txtMode.Text = lic.Mode switch
            {
                AuthorizationMode.Local => Loc.Get("Auth.ModeLocal"),
                AuthorizationMode.Remote => Loc.Get("Auth.ModeRemote"),
                AuthorizationMode.Trial => Loc.Get("Auth.ModeTrial"),
                _ => "-"
            };

            txtIssuedAt.Text = lic.IssuedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "-";
            txtExpiresAt.Text = lic.ExpiresAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? Loc.Get("Auth.Permanent");

            if (lic.EnabledFeatures != null && lic.EnabledFeatures.Count == 1 && lic.EnabledFeatures[0] == "*")
            {
                txtFeatures.Text = Loc.Get("Auth.AllFeatures");
            }
            else if (lic.EnabledFeatures != null)
            {
                txtFeatures.Text = string.Join(", ", lic.EnabledFeatures);
            }
            else
            {
                txtFeatures.Text = "-";
            }

            txtMessage.Text = lic.Message ?? "-";
        }
    }
}
