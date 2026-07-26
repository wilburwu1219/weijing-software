using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 场景仓储实现。
    /// </summary>
    public class SceneRepository : Repository<SceneEntity>, ISceneRepository
    {
        /// <summary>
        /// 构造函数。
        /// </summary>
        /// <param name="context">数据库上下文。</param>
        public SceneRepository(AppDbContext context) : base(context)
        {
        }

        /// <inheritdoc/>
        public async Task<List<SceneEntity>> GetEnabledScenesAsync()
        {
            return await _context.Scenes
                .AsNoTracking()
                .Where(s => s.Enabled)
                .OrderBy(s => s.Name)
                .ToListAsync();
        }

        /// <inheritdoc/>
        /// <remarks>
        /// 由于实体为无导航属性的 POCO，此处分别查询场景和动作，
        /// 调用方可从 SceneActions 表查询关联动作。
        /// </remarks>
        public async Task<SceneEntity?> GetWithActionsAsync(string sceneId)
        {
            var scene = await _context.Scenes
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == sceneId);

            return scene;
        }
    }
}
