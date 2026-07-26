using System.Collections.Generic;
using System.ComponentModel;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// 角色模型 — 定义用户角色和权限级别。
    /// Level: 0=管理员, 1=操作员, 2=访客
    /// </summary>
    public class Role : INotifyPropertyChanged
    {
        private string _id = string.Empty;
        private string _name = string.Empty;
        private int _level = 2;
        private string _description = string.Empty;
        private List<PagePermission> _pagePermissions = new List<PagePermission>();

        /// <summary>唯一标识</summary>
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        /// <summary>角色名称</summary>
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); }
        }

        /// <summary>权限级别：0=管理员, 1=操作员, 2=访客</summary>
        public int Level
        {
            get => _level;
            set { _level = value; OnPropertyChanged(nameof(Level)); }
        }

        /// <summary>角色描述</summary>
        public string Description
        {
            get => _description;
            set { _description = value; OnPropertyChanged(nameof(Description)); }
        }

        /// <summary>页面权限列表</summary>
        public List<PagePermission> PagePermissions
        {
            get => _pagePermissions;
            set { _pagePermissions = value ?? new List<PagePermission>(); OnPropertyChanged(nameof(PagePermissions)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
