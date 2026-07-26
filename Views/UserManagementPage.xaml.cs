using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;
using Newtonsoft.Json;

namespace KnxDebugger.Views
{
    /// <summary>
    /// 用户管理页面 — 管理系统用户的增删改查。
    /// 对应 DEMO 的 user.html。
    /// </summary>
    public partial class UserManagementPage : UserControl, IRefreshable
    {
        private readonly LogService _logger;
        private readonly ObservableCollection<UserDisplayItem> _users = new ObservableCollection<UserDisplayItem>();
        private readonly string _usersFilePath;
        private UserInfo _editingUser = null;

        public UserManagementPage(LogService logger)
        {
            _logger = logger;

            InitializeComponent();

            string configDir = ConfigPaths.ConfigDir;
            _usersFilePath = ConfigPaths.UsersJson;

            dgUsers.ItemsSource = _users;

            LoadUsers();
        }

        // ===================== 数据加载 ====================

        private void LoadUsers()
        {
            _users.Clear();

            try
            {
                if (File.Exists(_usersFilePath))
                {
                    string json = File.ReadAllText(_usersFilePath, Encoding.UTF8);
                    var users = JsonConvert.DeserializeObject<List<UserInfo>>(json);
                    if (users != null)
                    {
                        foreach (var u in users)
                        {
                            _users.Add(new UserDisplayItem(u));
                        }
                    }
                }

                // 确保至少有一个管理员账号
                if (_users.Count == 0)
                {
                    var admin = new UserInfo
                    {
                        UserType = UserType.Admin,
                        Username = "admin",
                        Password = "admin",
                        AreaRestriction = Loc.Get("User.AllAreas"),
                        Phone = ""
                    };
                    _users.Add(new UserDisplayItem(admin));
                    SaveUsers();
                }
            }
            catch (Exception ex)
            {
                _logger?.Log(LogCategory.System, LogLevel.Error, $"Load users failed: {ex.Message}");
            }
        }

        private void SaveUsers()
        {
            try
            {
                string dir = Path.GetDirectoryName(_usersFilePath);
                Directory.CreateDirectory(dir);

                var users = _users.Select(u => u.UserInfo).ToList();
                string json = JsonConvert.SerializeObject(users, Formatting.Indented);
                File.WriteAllText(_usersFilePath, json, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                _logger?.Log(LogCategory.System, LogLevel.Error, $"Save users failed: {ex.Message}");
            }
        }

        // ===================== 按钮事件 ====================

        private void BtnAddUser_Click(object sender, RoutedEventArgs e)
        {
            _editingUser = null;
            dialogTitle.Text = Loc.Get("User.AddUser");

            dlgType.Items.Clear();
            dlgType.Items.Add(Loc.Get("User.TypeAdmin"));
            dlgType.Items.Add(Loc.Get("User.TypeNormal"));
            dlgType.SelectedIndex = 1;

            dlgUsername.Text = "";
            dlgPassword.Text = "";
            dlgArea.Text = Loc.Get("User.AllAreas");
            dlgPhone.Text = "";

            dialogOverlay.Visibility = Visibility.Visible;
        }

        private void BtnEditUser_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is UserDisplayItem item)
            {
                _editingUser = item.UserInfo;
                dialogTitle.Text = Loc.Get("User.EditUser");

                dlgType.Items.Clear();
                dlgType.Items.Add(Loc.Get("User.TypeAdmin"));
                dlgType.Items.Add(Loc.Get("User.TypeNormal"));
                dlgType.SelectedIndex = (int)item.UserInfo.UserType;

                dlgUsername.Text = item.UserInfo.Username;
                dlgPassword.Text = item.UserInfo.Password;
                dlgArea.Text = item.UserInfo.AreaRestriction;
                dlgPhone.Text = item.UserInfo.Phone;

                dialogOverlay.Visibility = Visibility.Visible;
            }
        }

        private void BtnDeleteUser_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is UserDisplayItem item)
            {
                var result = MessageBox.Show(Loc.Get("User.ConfirmDelete"), Loc.Get("User.Title"),
                    MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    _users.Remove(item);
                    SaveUsers();
                }
            }
        }

        private void BtnDialogConfirm_Click(object sender, RoutedEventArgs e)
        {
            // 验证
            if (string.IsNullOrWhiteSpace(dlgUsername.Text))
            {
                MessageBox.Show("Username is required", Loc.Get("User.Title"), MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            UserType type = dlgType.SelectedIndex == 0 ? UserType.Admin : UserType.Normal;
            string area = string.IsNullOrWhiteSpace(dlgArea.Text) ? Loc.Get("User.AllAreas") : dlgArea.Text;

            if (_editingUser == null)
            {
                // 新增
                var newUser = new UserInfo
                {
                    UserType = type,
                    Username = dlgUsername.Text.Trim(),
                    Password = dlgPassword.Text,
                    AreaRestriction = area,
                    Phone = dlgPhone.Text.Trim()
                };
                _users.Add(new UserDisplayItem(newUser));
            }
            else
            {
                // 编辑
                _editingUser.UserType = type;
                _editingUser.Username = dlgUsername.Text.Trim();
                _editingUser.Password = dlgPassword.Text;
                _editingUser.AreaRestriction = area;
                _editingUser.Phone = dlgPhone.Text.Trim();

                // 刷新 DataGrid
                var item = _users.FirstOrDefault(u => u.UserInfo == _editingUser);
                item?.Refresh();
            }

            SaveUsers();
            dialogOverlay.Visibility = Visibility.Collapsed;
            _editingUser = null;
        }

        private void BtnDialogCancel_Click(object sender, RoutedEventArgs e)
        {
            dialogOverlay.Visibility = Visibility.Collapsed;
            _editingUser = null;
        }

        // ===================== IRefreshable ====================

        public void RefreshLanguage()
        {
            foreach (var u in _users)
            {
                u.Refresh();
            }
        }
    }

    /// <summary>
    /// 用户显示项 — 包装 UserInfo，提供 UserTypeDisplay 等绑定属性。
    /// </summary>
    public class UserDisplayItem : INotifyPropertyChangedImplementor
    {
        public UserInfo UserInfo { get; }

        public UserDisplayItem(UserInfo userInfo)
        {
            UserInfo = userInfo;
            userInfo.PropertyChanged += (s, e) => Refresh();
        }

        public string UserTypeDisplay => UserInfo.UserType == UserType.Admin
            ? Loc.Get("User.TypeAdmin")
            : Loc.Get("User.TypeNormal");

        public string Username => UserInfo.Username;
        public string Password => UserInfo.Password;
        public string AreaRestriction => UserInfo.AreaRestriction;
        public string Phone => UserInfo.Phone;

        public void Refresh()
        {
            OnPropertyChanged(nameof(UserTypeDisplay));
            OnPropertyChanged(nameof(Username));
            OnPropertyChanged(nameof(Password));
            OnPropertyChanged(nameof(AreaRestriction));
            OnPropertyChanged(nameof(Phone));
        }
    }

    /// <summary>简单的 INotifyPropertyChanged 实现基类</summary>
    public class INotifyPropertyChangedImplementor : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(propertyName));
        }
    }
}
