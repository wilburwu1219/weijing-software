using System.ComponentModel;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// 页面权限模型 — 定义角色对某个页面的访问和控制权限。
    /// 三级控制：可查看(CanView)、可控制(CanControl)、可配置(CanConfigure)。
    /// </summary>
    public class PagePermission : INotifyPropertyChanged
    {
        private string _id = string.Empty;
        private string _roleId = string.Empty;
        private string _pageKey = string.Empty;
        private bool _canView = false;
        private bool _canControl = false;
        private bool _canConfigure = false;

        /// <summary>唯一标识</summary>
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        /// <summary>关联角色 ID</summary>
        public string RoleId
        {
            get => _roleId;
            set { _roleId = value; OnPropertyChanged(nameof(RoleId)); }
        }

        /// <summary>页面标识键（如 "ControlPage", "TaskPage", "GatewayPage"）</summary>
        public string PageKey
        {
            get => _pageKey;
            set { _pageKey = value; OnPropertyChanged(nameof(PageKey)); }
        }

        /// <summary>是否可查看页面</summary>
        public bool CanView
        {
            get => _canView;
            set { _canView = value; OnPropertyChanged(nameof(CanView)); }
        }

        /// <summary>是否可控制设备</summary>
        public bool CanControl
        {
            get => _canControl;
            set { _canControl = value; OnPropertyChanged(nameof(CanControl)); }
        }

        /// <summary>是否可修改配置</summary>
        public bool CanConfigure
        {
            get => _canConfigure;
            set { _canConfigure = value; OnPropertyChanged(nameof(CanConfigure)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
