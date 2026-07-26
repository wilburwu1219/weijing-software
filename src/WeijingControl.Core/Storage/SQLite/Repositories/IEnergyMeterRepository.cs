using System.Collections.Generic;
using System.Threading.Tasks;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 电表配置仓储接口。
    /// </summary>
    public interface IEnergyMeterRepository : IRepository<EnergyMeterEntity>
    {
        /// <summary>获取所有启用的电表</summary>
        Task<List<EnergyMeterEntity>> GetEnabledMetersAsync();

        /// <summary>根据设备点位 ID 获取电表配置</summary>
        Task<EnergyMeterEntity?> GetByPointAsync(string pointId);
    }
}
