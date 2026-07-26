using System.Collections.Generic;
using System.Threading.Tasks;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 设备点位仓储接口。
    /// </summary>
    public interface IDevicePointRepository : IRepository<DevicePointEntity>
    {
        /// <summary>根据网关 ID 获取设备点位</summary>
        Task<List<DevicePointEntity>> GetByGatewayAsync(string gatewayId);

        /// <summary>根据位置路径获取设备点位</summary>
        Task<List<DevicePointEntity>> GetByLocationAsync(string locationPath);

        /// <summary>获取所有启用的设备点位</summary>
        Task<List<DevicePointEntity>> GetEnabledPointsAsync();
    }
}
