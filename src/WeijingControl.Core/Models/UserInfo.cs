using System;
using System.ComponentModel;
using Newtonsoft.Json;

namespace WeijingControl.Core.Models
{
    /// <summary>
    /// 用户类型枚举
    /// </summary>
    public enum UserType
    {
        /// <summary>管理员</summary>
        Admin,
        /// <summary>普通用户</summary>
        Normal
    }

    /// <summary>
    /// 用户信息模型 — 管理系统用户账号。
    /// 扩展字段支持角色关联和 BCrypt 密码哈希。
    /// </summary>
    public class UserInfo : INotifyPropertyChanged
    {
        private string _id = Guid.NewGuid().ToString();
        private UserType _userType = UserType.Normal;
        private string _username = string.Empty;
        private string _password = string.Empty;
        private string _areaRestriction = string.Empty;
        private string _phone = string.Empty;

        // === 扩展字段（v3 新增） ===
        private string _roleId = string.Empty;
        private string _passwordHash = string.Empty;
        private DateTime? _createdAt = null;
        private DateTime? _lastLoginAt = null;

        [JsonProperty("id")]
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        [JsonProperty("userType")]
        public UserType UserType
        {
            get => _userType;
            set { _userType = value; OnPropertyChanged(nameof(UserType)); }
        }

        [JsonProperty("username")]
        public string Username
        {
            get => _username;
            set { _username = value; OnPropertyChanged(nameof(Username)); }
        }

        [JsonProperty("password")]
        public string Password
        {
            get => _password;
            set { _password = value; OnPropertyChanged(nameof(Password)); }
        }

        [JsonProperty("areaRestriction")]
        public string AreaRestriction
        {
            get => _areaRestriction;
            set { _areaRestriction = value; OnPropertyChanged(nameof(AreaRestriction)); }
        }

        [JsonProperty("phone")]
        public string Phone
        {
            get => _phone;
            set { _phone = value; OnPropertyChanged(nameof(Phone)); }
        }

        // === 扩展字段（v3 新增） ===

        /// <summary>关联角色 ID</summary>
        public string RoleId
        {
            get => _roleId;
            set { _roleId = value; OnPropertyChanged(nameof(RoleId)); }
        }

        /// <summary>BCrypt 密码哈希（生产环境使用，Password 字段仅用于过渡期明文兼容）</summary>
        public string PasswordHash
        {
            get => _passwordHash;
            set { _passwordHash = value; OnPropertyChanged(nameof(PasswordHash)); }
        }

        /// <summary>账号创建时间（UTC，可空表示旧数据）</summary>
        public DateTime? CreatedAt
        {
            get => _createdAt;
            set { _createdAt = value; OnPropertyChanged(nameof(CreatedAt)); }
        }

        /// <summary>最后登录时间（UTC，可空）</summary>
        public DateTime? LastLoginAt
        {
            get => _lastLoginAt;
            set { _lastLoginAt = value; OnPropertyChanged(nameof(LastLoginAt)); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
