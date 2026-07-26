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
    /// 设备点位服务 — 管理设备点位列表的 CRUD、查询、持久化。
    /// 通过 PointsChanged 事件通知 UI 刷新。
    /// </summary>
    public class DevicePointService
    {
        private readonly List<DevicePoint> _points = new List<DevicePoint>();
        private readonly string _configDir;
        private readonly string _filePath;

        /// <summary>设备点位列表</summary>
        public List<DevicePoint> Points => _points;

        /// <summary>点位变化事件（增删改时触发）</summary>
        public event Action PointsChanged;

        public DevicePointService()
        {
            _configDir = ConfigPaths.ConfigDir;
            _filePath = ConfigPaths.DevicePointsJson;
        }

        // ===================== 查询 =====================

        /// <summary>按 ID 获取设备点位</summary>
        public DevicePoint GetById(string id)
        {
            return _points.FirstOrDefault(p => p.Id == id);
        }

        /// <summary>按区域获取设备点位列表</summary>
        public List<DevicePoint> GetByArea(string area)
        {
            return _points.Where(p => p.Area == area).ToList();
        }

        /// <summary>获取所有去重区域列表</summary>
        public List<string> GetAreas()
        {
            return _points
                .Select(p => p.Area)
                .Where(a => !string.IsNullOrEmpty(a))
                .Distinct()
                .OrderBy(a => a)
                .ToList();
        }

        /// <summary>按状态地址查找设备点位</summary>
        public DevicePoint FindByStatusAddress(string groupAddress)
        {
            if (string.IsNullOrEmpty(groupAddress)) return null;
            string addr = groupAddress.Trim();
            return _points.FirstOrDefault(p =>
                string.Equals(p.StatusAddress?.Trim(), addr, StringComparison.OrdinalIgnoreCase));
        }

        // ===================== CRUD =====================

        /// <summary>添加设备点位</summary>
        public void Add(DevicePoint point)
        {
            if (point == null) return;
            if (string.IsNullOrEmpty(point.Id))
                point.Id = Guid.NewGuid().ToString();
            _points.Add(point);
            PointsChanged?.Invoke();
        }

        /// <summary>更新设备点位（替换同 ID 的点位）</summary>
        public void Update(DevicePoint point)
        {
            if (point == null) return;
            var existing = GetById(point.Id);
            if (existing != null)
            {
                int idx = _points.IndexOf(existing);
                _points[idx] = point;
                PointsChanged?.Invoke();
            }
        }

        /// <summary>删除设备点位</summary>
        public void Remove(string id)
        {
            var point = GetById(id);
            if (point != null)
            {
                _points.Remove(point);
                PointsChanged?.Invoke();
            }
        }

        // ===================== 持久化 =====================

        /// <summary>从 JSON 文件加载设备点位</summary>
        public void Load()
        {
            try
            {
                if (!File.Exists(_filePath)) return;
                string json = File.ReadAllText(_filePath, Encoding.UTF8);
                var points = JsonConvert.DeserializeObject<List<DevicePoint>>(json);
                if (points != null)
                {
                    _points.Clear();
                    _points.AddRange(points);
                }
            }
            catch (Exception ex)
            {
                System.Windows.Application.Current?.Dispatcher?.BeginInvoke(() =>
                {
                    App.WriteLog($"[DevicePointService.Load] {ex.Message}");
                });
            }
        }

        /// <summary>保存设备点位到 JSON 文件</summary>
        public void Save()
        {
            try
            {
                Directory.CreateDirectory(_configDir);
                string json = JsonConvert.SerializeObject(_points, Formatting.Indented);
                File.WriteAllText(_filePath, json, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                System.Windows.Application.Current?.Dispatcher?.BeginInvoke(() =>
                {
                    App.WriteLog($"[DevicePointService.Save] {ex.Message}");
                });
            }
        }

        /// <summary>从外部 JSON 文件导入设备点位</summary>
        public void ImportJson(string filePath)
        {
            string json = File.ReadAllText(filePath, Encoding.UTF8);
            var points = JsonConvert.DeserializeObject<List<DevicePoint>>(json);
            if (points != null)
            {
                _points.Clear();
                _points.AddRange(points);
                PointsChanged?.Invoke();
            }
        }

        /// <summary>导出设备点位到外部 JSON 文件</summary>
        public void ExportJson(string filePath)
        {
            string json = JsonConvert.SerializeObject(_points, Formatting.Indented);
            File.WriteAllText(filePath, json, Encoding.UTF8);
        }
    }
}
