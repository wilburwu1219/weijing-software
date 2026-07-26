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
    /// spaces.json 顶层结构
    /// </summary>
    internal class SpacesFile
    {
        [JsonProperty("areas")]
        public List<Area> Areas { get; set; } = new List<Area>();

        [JsonProperty("floors")]
        public List<Floor> Floors { get; set; } = new List<Floor>();

        [JsonProperty("rooms")]
        public List<Room> Rooms { get; set; } = new List<Room>();
    }

    /// <summary>
    /// 空间三级 CRUD + 持久化。
    /// - 排序默认按 OrderIndex 升序，其次按 Name。
    /// - 删除策略：删 Area → 其下 Floor / Room 一并删；删 Floor → 其下 Room.FloorId 置 null。
    /// </summary>
    public class SpaceService
    {
        private readonly List<Area> _areas = new List<Area>();
        private readonly List<Floor> _floors = new List<Floor>();
        private readonly List<Room> _rooms = new List<Room>();

        /// <summary>数据变更事件（增删改后触发，UI 可订阅刷新）</summary>
        public event Action SpacesChanged;

        // ===================== 加载 / 保存 =====================

        /// <summary>从 spaces.json 加载；若不存在则预置 1 条示例数据。</summary>
        public void Load()
        {
            _areas.Clear();
            _floors.Clear();
            _rooms.Clear();

            try
            {
                if (File.Exists(ConfigPaths.SpacesJson))
                {
                    string json = File.ReadAllText(ConfigPaths.SpacesJson, Encoding.UTF8);
                    var file = JsonConvert.DeserializeObject<SpacesFile>(json);
                    if (file != null)
                    {
                        if (file.Areas != null) _areas.AddRange(file.Areas);
                        if (file.Floors != null) _floors.AddRange(file.Floors);
                        if (file.Rooms != null) _rooms.AddRange(file.Rooms);
                    }
                }
            }
            catch (Exception ex)
            {
                App.WriteLog($"[SpaceService.Load] {ex.Message}");
            }

            if (_areas.Count == 0 && _floors.Count == 0 && _rooms.Count == 0)
            {
                SeedDefault();
                Save();
            }
        }

        /// <summary>保存到 spaces.json。</summary>
        public void Save()
        {
            try
            {
                Directory.CreateDirectory(ConfigPaths.ConfigDir);
                var file = new SpacesFile
                {
                    Areas = _areas,
                    Floors = _floors,
                    Rooms = _rooms
                };
                string json = JsonConvert.SerializeObject(file, Formatting.Indented);
                File.WriteAllText(ConfigPaths.SpacesJson, json, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                App.WriteLog($"[SpaceService.Save] {ex.Message}");
            }
        }

        /// <summary>预置 1 条示例数据（默认区域 / 1F / 大厅）</summary>
        private void SeedDefault()
        {
            var area = new Area { Name = "默认区域", Code = "AREA-01", OrderIndex = 0 };
            var floor = new Floor { AreaId = area.Id, Name = "1F", LevelIndex = 1, OrderIndex = 0 };
            var room = new Room
            {
                AreaId = area.Id,
                FloorId = floor.Id,
                Name = "大厅",
                Code = "ROOM-01",
                AreaM2 = 0,
                OrderIndex = 0
            };
            _areas.Add(area);
            _floors.Add(floor);
            _rooms.Add(room);
        }

        // ===================== 查询 =====================

        /// <summary>获取所有区域（按 OrderIndex 升序，其次按 Name）</summary>
        public IEnumerable<Area> GetAreas()
        {
            return _areas.OrderBy(a => a.OrderIndex).ThenBy(a => a.Name).ToList();
        }

        /// <summary>按区域获取楼层；areaId 为空返回全部</summary>
        public IEnumerable<Floor> GetFloors(string areaId = null)
        {
            IEnumerable<Floor> q = _floors;
            if (!string.IsNullOrEmpty(areaId))
                q = q.Where(f => f.AreaId == areaId);
            return q.OrderBy(f => f.LevelIndex).ThenBy(f => f.OrderIndex).ThenBy(f => f.Name).ToList();
        }

        /// <summary>
        /// 按楼层 + 区域获取房间。
        /// - floorId 非空 → 精确按 FloorId 过滤
        /// - floorId 为空且 areaId 非空 → 返回该区域下所有房间（含 FloorId=null 直挂 Area 的）
        /// - 两者都空 → 返回全部
        /// </summary>
        public IEnumerable<Room> GetRooms(string floorId = null, string areaId = null)
        {
            IEnumerable<Room> q = _rooms;
            if (!string.IsNullOrEmpty(floorId))
                q = q.Where(r => r.FloorId == floorId);
            else if (!string.IsNullOrEmpty(areaId))
                q = q.Where(r => r.AreaId == areaId);
            return q.OrderBy(r => r.OrderIndex).ThenBy(r => r.Name).ToList();
        }

        /// <summary>按 ID 查区域</summary>
        public Area GetAreaById(string id) => _areas.FirstOrDefault(a => a.Id == id);

        /// <summary>按 ID 查楼层</summary>
        public Floor GetFloorById(string id) => _floors.FirstOrDefault(f => f.Id == id);

        /// <summary>按 ID 查房间</summary>
        public Room GetRoomById(string id) => _rooms.FirstOrDefault(r => r.Id == id);

        // ===================== 区域 CRUD =====================

        public void AddArea(Area area)
        {
            if (area == null) return;
            if (string.IsNullOrEmpty(area.Id)) area.Id = Guid.NewGuid().ToString();
            _areas.Add(area);
            Save();
            SpacesChanged?.Invoke();
        }

        public void UpdateArea(Area area)
        {
            if (area == null) return;
            var existing = GetAreaById(area.Id);
            if (existing == null) return;
            existing.Name = area.Name;
            existing.Code = area.Code;
            existing.Description = area.Description;
            existing.OrderIndex = area.OrderIndex;
            Save();
            SpacesChanged?.Invoke();
        }

        /// <summary>删 Area → 其下 Floor / Room 一并删除</summary>
        public void DeleteArea(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            var area = GetAreaById(id);
            if (area == null) return;

            _rooms.RemoveAll(r => r.AreaId == id);
            _floors.RemoveAll(f => f.AreaId == id);
            _areas.Remove(area);

            Save();
            SpacesChanged?.Invoke();
        }

        // ===================== 楼层 CRUD =====================

        public void AddFloor(Floor floor)
        {
            if (floor == null) return;
            if (string.IsNullOrEmpty(floor.Id)) floor.Id = Guid.NewGuid().ToString();
            _floors.Add(floor);
            Save();
            SpacesChanged?.Invoke();
        }

        public void UpdateFloor(Floor floor)
        {
            if (floor == null) return;
            var existing = GetFloorById(floor.Id);
            if (existing == null) return;
            existing.AreaId = floor.AreaId;
            existing.Name = floor.Name;
            existing.LevelIndex = floor.LevelIndex;
            existing.OrderIndex = floor.OrderIndex;
            Save();
            SpacesChanged?.Invoke();
        }

        /// <summary>删 Floor → 其下 Room.FloorId 置 null（挂到 Area）</summary>
        public void DeleteFloor(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            var floor = GetFloorById(id);
            if (floor == null) return;

            foreach (var r in _rooms.Where(r => r.FloorId == id).ToList())
            {
                r.FloorId = null;
            }
            _floors.Remove(floor);

            Save();
            SpacesChanged?.Invoke();
        }

        // ===================== 房间 CRUD =====================

        public void AddRoom(Room room)
        {
            if (room == null) return;
            if (string.IsNullOrEmpty(room.Id)) room.Id = Guid.NewGuid().ToString();
            _rooms.Add(room);
            Save();
            SpacesChanged?.Invoke();
        }

        public void UpdateRoom(Room room)
        {
            if (room == null) return;
            var existing = GetRoomById(room.Id);
            if (existing == null) return;
            existing.AreaId = room.AreaId;
            existing.FloorId = room.FloorId;
            existing.Name = room.Name;
            existing.Code = room.Code;
            existing.AreaM2 = room.AreaM2;
            existing.Description = room.Description;
            existing.OrderIndex = room.OrderIndex;
            Save();
            SpacesChanged?.Invoke();
        }

        public void DeleteRoom(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            var room = GetRoomById(id);
            if (room == null) return;
            _rooms.Remove(room);
            Save();
            SpacesChanged?.Invoke();
        }
    }
}
