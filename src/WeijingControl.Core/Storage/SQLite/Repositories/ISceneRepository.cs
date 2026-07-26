using System.Collections.Generic;
using System.Threading.Tasks;
using WeijingControl.Core.Storage.SQLite.Entities;

namespace WeijingControl.Core.Storage.SQLite.Repositories
{
    /// <summary>
    /// 场景仓储接口。
    /// </summary>
    public interface ISceneRepository : IRepository<SceneEntity>
    {
        /// <summary>获取所有启用的场景</summary>
        Task<List<SceneEntity>> GetEnabledScenesAsync();

        /// <summary>获取场景及其关联动作</summary>
        Task<SceneEntity?> GetWithActionsAsync(string sceneId);
    }
}
