using System;
using System.ComponentModel;
using Newtonsoft.Json;

namespace KnxDebugger.Models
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
    /// 对应 DEMO 用户管理页面的用户记录。
    /// </summary>
    public class UserInfo : INotifyPropertyChanged
    {
        private string _id = Guid.NewGuid().ToString();
        private UserType _userType = UserType.Normal;
        private string _username = string.Empty;
        private string _password = string.Empty;
        private string _areaRestriction = string.Empty;
        private string _phone = string.Empty;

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

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
