using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 网关仓储实现。
    /// </summary>
    public class GatewayRepository : Repository<GatewayEntity>, IGatewayRepository
    {
        /// <summary>
        /// 构造函数。
        /// </summary>
        /// <param name="context">数据库上下文。</param>
        public GatewayRepository(AppDbContext context) : base(context)
        {
        }

        /// <inheritdoc/>
        public async Task<List<GatewayEntity>> GetEnabledGatewaysAsync()
        {
            return await _context.Gateways
                .AsNoTracking()
                .Where(g => g.Enabled)
                .OrderBy(g => g.SortOrder)
                .ToListAsync();
        }

        /// <inheritdoc/>
        public async Task<List<GatewayEntity>> GetByConnectionModeAsync(string connectionMode)
        {
            return await _context.Gateways
                .AsNoTracking()
                .Where(g => g.ConnectionMode == connectionMode)
                .OrderBy(g => g.SortOrder)
                .ToListAsync();
        }
    }
}
