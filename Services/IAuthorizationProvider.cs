using System.Threading;
using System.Threading.Tasks;
using KnxDebugger.Models;

namespace KnxDebugger.Services
{
    /// <summary>
    /// 授权 Provider 接口 —— 供 AuthService 委托到不同的授权来源。
    /// </summary>
    public interface IAuthorizationProvider
    {
        /// <summary>授权模式</summary>
        AuthorizationMode Mode { get; }

        /// <summary>校验当前授权（首次或刷新）</summary>
        Task<License> ValidateAsync(CancellationToken ct = default);

        /// <summary>刷新授权（本地永久版通常等同于 Validate）</summary>
        Task<License> RefreshAsync(CancellationToken ct = default);
    }
}
