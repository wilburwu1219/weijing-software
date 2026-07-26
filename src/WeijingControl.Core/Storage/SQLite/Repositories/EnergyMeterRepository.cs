using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 电表配置仓储实现。
    /// </summary>
    public class EnergyMeterRepository : Repository<EnergyMeterEntity>, IEnergyMeterRepository
    {
        /// <summary>
        /// 构造函数。
        /// </summary>
        /// <param name="context">数据库上下文。</param>
        public EnergyMeterRepository(AppDbContext context) : base(context)
        {
        }

        /// <inheritdoc/>
        public async Task<List<EnergyMeterEntity>> GetEnabledMetersAsync()
        {
            return await _context.EnergyMeters
                .AsNoTracking()
                .Where(m => m.Enabled)
                .OrderBy(m => m.Location)
                .ToListAsync();
        }

        /// <inheritdoc/>
        public async Task<EnergyMeterEntity?> GetByPointAsync(string pointId)
        {
            return await _context.EnergyMeters
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.PointId == pointId);
        }
    }
}
