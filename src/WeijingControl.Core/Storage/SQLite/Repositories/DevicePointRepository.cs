using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 设备点位仓储实现。
    /// </summary>
    public class DevicePointRepository : Repository<DevicePointEntity>, IDevicePointRepository
    {
        /// <summary>
        /// 构造函数。
        /// </summary>
        /// <param name="context">数据库上下文。</param>
        public DevicePointRepository(AppDbContext context) : base(context)
        {
        }

        /// <inheritdoc/>
        public async Task<List<DevicePointEntity>> GetByGatewayAsync(string gatewayId)
        {
            return await _context.DevicePoints
                .AsNoTracking()
                .Where(d => d.GatewayId == gatewayId)
                .OrderBy(d => d.Area)
                .ThenBy(d => d.Room)
                .ToListAsync();
        }

        /// <inheritdoc/>
        public async Task<List<DevicePointEntity>> GetByLocationAsync(string locationPath)
        {
            return await _context.DevicePoints
                .AsNoTracking()
                .Where(d => d.LocationPath == locationPath)
                .OrderBy(d => d.Name)
                .ToListAsync();
        }

        /// <inheritdoc/>
        public async Task<List<DevicePointEntity>> GetEnabledPointsAsync()
        {
            return await _context.DevicePoints
                .AsNoTracking()
                .Where(d => d.Enabled)
                .OrderBy(d => d.Area)
                .ThenBy(d => d.Room)
                .ThenBy(d => d.Name)
                .ToListAsync();
        }
    }
}
