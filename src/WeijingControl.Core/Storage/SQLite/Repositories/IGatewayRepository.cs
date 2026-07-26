using System.Collections.Generic;
using System.Threading.Tasks;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 网关仓储接口。
    /// </summary>
    public interface IGatewayRepository : IRepository<GatewayEntity>
    {
        /// <summary>获取所有启用的网关</summary>
        Task<List<GatewayEntity>> GetEnabledGatewaysAsync();

        /// <summary>根据连接模式获取网关列表</summary>
        Task<List<GatewayEntity>> GetByConnectionModeAsync(string connectionMode);
    }
}
