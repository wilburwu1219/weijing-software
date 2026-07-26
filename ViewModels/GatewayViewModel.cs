using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WeijingControl.Core.Models;
using WeijingControl.Core.Models.Enums;

namespace KnxDebugger.ViewModels
{
    /// <summary>
    /// 网关管理页面 ViewModel — 使用 CommunityToolkit.Mvvm。
    /// 管理 GatewayConfig 集合和统计信息，提供增删改查命令。
    /// 
    /// 注：实际页面使用 code-behind 模式管理状态，此 ViewModel 供 MVVM 模式可选使用。
    /// </summary>
    public partial class GatewayViewModel : ObservableObject
    {
        /// <summary>网关列表</summary>
        [ObservableProperty]
        private ObservableCollection<GatewayConfig> _gateways = new();

        /// <summary>已连接网关数</summary>
        [ObservableProperty]
        private int _connectedCount;

        /// <summary>网关总数</summary>
        [ObservableProperty]
        private int _totalCount;

        /// <summary>总活动连接数</summary>
        [ObservableProperty]
        private int _totalConnections;

        /// <summary>平均负载百分比</summary>
        [ObservableProperty]
        private double _averageLoad;

        /// <summary>是否正在执行批量操作</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ConnectAllCommand))]
        [NotifyCanExecuteChangedFor(nameof(DisconnectAllCommand))]
        [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
        private bool _isBusy;

        // ═══════════════════════════════════════════════════════════════
        // Commands
        // ═══════════════════════════════════════════════════════════════

        /// <summary>添加网关命令</summary>
        [RelayCommand]
        private void AddGateway()
        {
            var newGateway = new GatewayConfig
            {
                Name = $"Gateway-{Gateways.Count + 1}",
                IpAddress = "192.168.1.",
                Port = 3671,
                ConnectionMode = GatewayConnectionMode.Tunneling,
                Enabled = true
            };
            Gateways.Add(newGateway);
            TotalCount = Gateways.Count;
        }

        /// <summary>连接全部网关命令</summary>
        [RelayCommand(CanExecute = nameof(CanExecuteBatch))]
        private async Task ConnectAllAsync()
        {
            IsBusy = true;
            try
            {
                await Task.Delay(100); // 实际调用 _gatewayManager.ConnectAllAsync()
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>断开全部网关命令</summary>
        [RelayCommand(CanExecute = nameof(CanExecuteBatch))]
        private async Task DisconnectAllAsync()
        {
            IsBusy = true;
            try
            {
                await Task.Delay(100); // 实际调用 _gatewayManager.DisconnectAllAsync()
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>刷新命令</summary>
        [RelayCommand(CanExecute = nameof(CanExecuteBatch))]
        private void Refresh()
        {
            TotalCount = Gateways.Count;
            ConnectedCount = 0; // 实际从 _gatewayManager 获取
        }

        /// <summary>删除网关命令</summary>
        [RelayCommand]
        private void DeleteGateway(GatewayConfig? gateway)
        {
            if (gateway != null)
            {
                Gateways.Remove(gateway);
                TotalCount = Gateways.Count;
            }
        }

        // ═══════════════════════════════════════════════════════════════
        // 辅助
        // ═══════════════════════════════════════════════════════════════

        private bool CanExecuteBatch() => !IsBusy;

        /// <summary>更新统计信息</summary>
        public void UpdateStatistics()
        {
            TotalCount = Gateways.Count;
            ConnectedCount = 0;
            TotalConnections = 0;

            foreach (var gw in Gateways)
            {
                if (gw.Enabled)
                    ConnectedCount++;
            }

            AverageLoad = TotalCount > 0
                ? (double)TotalConnections / (TotalCount * 10) * 100
                : 0;
        }
    }
}
