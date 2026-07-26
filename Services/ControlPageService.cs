using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using KnxDebugger.Models;
using Newtonsoft.Json;

namespace KnxDebugger.Services
{
    /// <summary>
    /// 控制页组态配置服务 —— 对 <c>controlpages.json</c> 做 CRUD 并暴露 <see cref="ConfigsChanged"/> 事件。
    /// 一个 Room（SpaceId）对应一份 <see cref="ControlPageConfig"/>；保存以 SpaceId 作为 upsert 键。
    /// 与现有 <see cref="SpaceService"/>（spaces.json）并存，互不干扰。
    /// </summary>
    public class ControlPageService
    {
        private static readonly string FilePath =
            Path.Combine(ConfigPaths.ConfigDir, "controlpages.json");

        private readonly List<ControlPageConfig> _configs = new List<ControlPageConfig>();

        /// <summary>配置变更事件（增 / 删 / 改后触发，UI 可订阅刷新）</summary>
        public event Action ConfigsChanged;

        // ===================== 加载 / 保存 =====================

        /// <summary>从 controlpages.json 加载；文件不存在则初始化为空集合。</summary>
        public void Load()
        {
            _configs.Clear();
            try
            {
                if (File.Exists(FilePath))
                {
                    string json = File.ReadAllText(FilePath, Encoding.UTF8);
                    var list = JsonConvert.DeserializeObject<List<ControlPageConfig>>(json);
                    if (list != null)
                        _configs.AddRange(list);
                }
            }
            catch (Exception ex)
            {
                App.WriteLog($"[ControlPageService.Load] {ex.Message}");
            }
        }

        /// <summary>保存到 controlpages.json。</summary>
        public void Save()
        {
            try
            {
                Directory.CreateDirectory(ConfigPaths.ConfigDir);
                string json = JsonConvert.SerializeObject(_configs, Formatting.Indented);
                File.WriteAllText(FilePath, json, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                App.WriteLog($"[ControlPageService.Save] {ex.Message}");
            }
        }

        // ===================== 查询 =====================

        /// <summary>获取所有组态配置</summary>
        public IEnumerable<ControlPageConfig> GetAll() => _configs.ToList();

        /// <summary>按 SpaceId（Room.Id）取配置；不存在返回 null。</summary>
        public ControlPageConfig GetBySpaceId(string spaceId)
        {
            if (string.IsNullOrEmpty(spaceId)) return null;
            return _configs.FirstOrDefault(c => c.SpaceId == spaceId);
        }

        // ===================== 增删改 =====================

        /// <summary>
        /// 保存（upsert）一份配置：若已存在同 SpaceId 则整体替换，否则新增。
        /// Id 为空时取 SpaceId 作为稳定 ID。
        /// </summary>
        public void Save(ControlPageConfig cfg)
        {
            if (cfg == null) return;
            if (string.IsNullOrEmpty(cfg.Id))
                cfg.Id = cfg.SpaceId;
            if (string.IsNullOrEmpty(cfg.SpaceId))
                cfg.SpaceId = cfg.Id;

            var existing = _configs.FirstOrDefault(c => c.SpaceId == cfg.SpaceId);
            if (existing != null)
            {
                int idx = _configs.IndexOf(existing);
                _configs[idx] = cfg;
            }
            else
            {
                _configs.Add(cfg);
            }
            Save();
            ConfigsChanged?.Invoke();
        }

        /// <summary>按 ID 删除配置。</summary>
        public void Delete(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            var target = _configs.FirstOrDefault(c => c.Id == id);
            if (target == null) return;
            _configs.Remove(target);
            Save();
            ConfigsChanged?.Invoke();
        }
    }
}
