using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 用户仓储实现。
    /// </summary>
    public class UserRepository : Repository<UserEntity>, IUserRepository
    {
        /// <summary>
        /// 构造函数。
        /// </summary>
        /// <param name="context">数据库上下文。</param>
        public UserRepository(AppDbContext context) : base(context)
        {
        }

        /// <inheritdoc/>
        public async Task<UserEntity?> GetByUsernameAsync(string username)
        {
            return await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Username == username);
        }

        /// <inheritdoc/>
        public async Task<List<UserEntity>> GetByRoleAsync(string roleId)
        {
            return await _context.Users
                .AsNoTracking()
                .Where(u => u.RoleId == roleId)
                .ToListAsync();
        }
    }
}
