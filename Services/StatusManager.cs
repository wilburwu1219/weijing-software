using System;
using System.Windows;
using System.Windows.Threading;
using Knx.Falcon;
using KnxDebugger.Models;

using DeviceType = WeijingControl.Core.Models.DeviceType;
namespace KnxDebugger.Services
{
    /// <summary>
    /// 状态同步管理器 — 订阅 KNX 总线报文，匹配设备点位，
    /// 解码并更新设备当前值，同时记录历史和日志。
    /// </summary>
    public class StatusManager
    {
        private readonly KnxService _knx;
        private readonly DevicePointService _devicePoints;
        private readonly HistoryService _history;
        private readonly LogService _logger;

        /// <summary>
        /// 构造函数（依赖注入）
        /// </summary>
        /// <param name="knx">KNX 总线服务</param>
        /// <param name="devicePoints">设备点位服务</param>
        /// <param name="history">历史记录服务</param>
        /// <param name="logger">日志服务</param>
        public StatusManager(KnxService knx, DevicePointService devicePoints, HistoryService history, LogService logger)
        {
            _knx = knx;
            _devicePoints = devicePoints;
            _history = history;
            _logger = logger;
        }

        /// <summary>开始监听总线报文</summary>
        public void Start()
        {
            _knx.GroupMessageReceived += OnGroupMessageReceived;
        }

        /// <summary>停止监听总线报文</summary>
        public void Stop()
        {
            _knx.GroupMessageReceived -= OnGroupMessageReceived;
        }

        /// <summary>
        /// 总线报文回调 — 在非 UI 线程触发
        /// </summary>
        private void OnGroupMessageReceived(GroupEventArgs e)
        {
            try
            {
                string destAddr = e.DestinationAddress.ToString().Trim();

                // 按状态地址查找设备点位
                var point = _devicePoints.FindByStatusAddress(destAddr);
                if (point == null) return;

                // 解码值
                string dptHint = point.DptType;
                string decodedValue = DptDecoder.Decode(e.Value, dptHint);

                // 在 UI 线程更新设备当前值（触发 PropertyChanged）
                Application.Current?.Dispatcher?.BeginInvoke(new Action(() =>
                {
                    point.CurrentValue = decodedValue;
                }));

                // 记录历史
                var record = new HistoryRecord
                {
                    Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    PointName = point.Name,
                    GroupAddress = destAddr,
                    Value = decodedValue,
                    DptType = point.DptType,
                    DeviceType = point.DeviceType.ToString()
                };
                _history.Record(record);

                // 记录日志
                _logger.Log(LogCategory.System, LogLevel.Info,
                    Loc.GetText("Log.System.StatusUpdated", point.Name, decodedValue));
            }
            catch (Exception ex)
            {
                App.WriteLog($"[StatusManager.OnGroupMessageReceived] {ex.Message}");
            }
        }
    }
}
