using KnxDebugger.Models;

namespace KnxDebugger.Services
{
    /// <summary>
    /// 编辑模式枚举。
    /// - Design：设计模式（可编辑布局 / 增删改空间 / 拖拽控件）。
    /// - Operate：操作模式（仅控制与预览）。
    /// </summary>
    public enum EditMode
    {
        /// <summary>设计模式（管理员）</summary>
        Design,
        /// <summary>操作模式（操作员 / 管理员预览）</summary>
        Operate
    }

    /// <summary>
    /// 权限服务 —— 包装 <see cref="AuthService"/> 的当前登录用户，
    /// 对外暴露 <see cref="Mode"/> / <see cref="IsAdministrator"/> / <see cref="CanDesign"/> 等。
    /// 管理员默认进入 Design，可切到 Operate；操作员（Normal）强制 Operate 且 ToggleMode 禁用。
    /// 通过 <see cref="ModeChanged"/> 事件通知 UI 刷新可见性。
    /// </summary>
    public class PermissionService
    {
        /// <summary>模式变化事件（切 Design/Operate 后触发）</summary>
        public event Action ModeChanged;

        /// <summary>当前是否为管理员（UserType == Admin）</summary>
        public bool IsAdministrator => App.Auth?.CurrentUser?.UserType == UserType.Admin;

        /// <summary>当前编辑模式（管理员默认 Design，操作员强制 Operate）</summary>
        public EditMode Mode { get; private set; } = EditMode.Operate;

        /// <summary>是否允许进入设计模式（仅管理员）</summary>
        public bool CanDesign => IsAdministrator;

        /// <summary>是否允许下发控制（操作 / 设计都允许控制，这里恒为 true）</summary>
        public bool CanControl => true;

        /// <summary>是否允许切换模式（仅管理员可切换；操作员禁用）</summary>
        public bool CanToggle => IsAdministrator;

        /// <summary>是否为设计模式（供 XAML 绑定）</summary>
        public bool IsDesignMode => Mode == EditMode.Design;

        public PermissionService()
        {
            // 构造时（登录后）根据当前用户决定初始模式。
            Mode = IsAdministrator ? EditMode.Design : EditMode.Operate;
        }

        /// <summary>设置模式；操作员试图进入 Design 会被拒绝。</summary>
        public void SetMode(EditMode mode)
        {
            if (mode == EditMode.Design && !CanDesign) return; // 操作员不可进入设计
            if (Mode == mode) return;
            Mode = mode;
            ModeChanged?.Invoke();
        }

        /// <summary>在设计 / 操作之间切换（操作员无效果）</summary>
        public void ToggleMode()
        {
            SetMode(Mode == EditMode.Design ? EditMode.Operate : EditMode.Design);
        }
    }
}
