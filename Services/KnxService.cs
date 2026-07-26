using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Knx.Falcon;
using Knx.Falcon.Configuration;
using Knx.Falcon.Discovery;
using Knx.Falcon.Sdk;
using WeijingControl.Core.Knx;

namespace KnxDebugger.Services
{
    /// <summary>
    /// KNX 总线服务 — 封装 Falcon SDK，提供连接/发送/接收/发现等高级 API
    /// </summary>
    public class KnxService : IDisposable
    {
        private KnxBus _bus;
        private bool _disposed;

        /// <summary>
        /// 接收端精确去重器：150ms 窗口内逐字节相同的报文只向上投递一次，
        /// 抑制外部设备重传 / 接口回声造成的重复呈现。仅作用于接收入口，不影响任何发送路径。
        /// </summary>
        private readonly TelegramDeduplicator _dedupe = new(TimeSpan.FromMilliseconds(150));

        /// <summary>连接状态变化事件</summary>
        public event Action<string, BusConnectionState> ConnectionStateChanged;

        /// <summary>总线报文接收事件</summary>
        public event Action<GroupEventArgs> GroupMessageReceived;

        /// <summary>日志事件</summary>
        public event Action<string> LogMessage;

        /// <summary>收发计数变化事件</summary>
        public event Action CountersChanged;

        /// <summary>发送计数</summary>
        public int SendCount { get; private set; }

        /// <summary>接收计数</summary>
        public int ReceiveCount { get; private set; }

        /// <summary>当前连接状态</summary>
        public BusConnectionState ConnectionState => _bus?.ConnectionState ?? BusConnectionState.Closed;

        /// <summary>是否已连接</summary>
        public bool IsConnected => ConnectionState == BusConnectionState.Connected;

        // ===================== 连接管理 =====================

        /// <summary>
        /// 通过 IP 隧道方式连接 KNX 总线
        /// </summary>
        public async Task<bool> ConnectIpTunneling(string ip, int port)
        {
            try
            {
                LogMessage?.Invoke(Loc.GetText("Log.Knx.ConnectingTunnel", ip, port));

                var parameters = new IpTunnelingConnectorParameters
                {
                    HostAddress = ip,
                    IpPort = port,
                    UseNat = false,
                };
                _bus = new KnxBus(parameters);

                RegisterBusEvents();

                await _bus.ConnectAsync();
                LogMessage?.Invoke(Loc.GetText("Log.Knx.TunnelConnected", _bus.ConnectionState));
                return true;
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke(Loc.GetText("Log.Knx.TunnelFailed", ex.Message));
                CleanupBus();
                return false;
            }
        }

        /// <summary>
        /// 通过 IP 路由方式连接 KNX 总线（多播）
        /// </summary>
        public async Task<bool> ConnectIpRouting(string localIp = null)
        {
            try
            {
                LogMessage?.Invoke(Loc.Get("Log.Knx.ConnectingRoute"));

                IpRoutingConnectorParameters parameters;
                if (!string.IsNullOrEmpty(localIp))
                {
                    var ipAddr = System.Net.IPAddress.Parse(localIp);
                    parameters = new IpRoutingConnectorParameters(ipAddr);
                }
                else
                {
                    parameters = new IpRoutingConnectorParameters();
                }

                _bus = new KnxBus(parameters);
                RegisterBusEvents();

                await _bus.ConnectAsync();
                LogMessage?.Invoke(Loc.GetText("Log.Knx.RouteConnected", _bus.ConnectionState));
                return true;
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke(Loc.GetText("Log.Knx.RouteFailed", ex.Message));
                CleanupBus();
                return false;
            }
        }

        /// <summary>
        /// 通过 USB 连接 KNX 总线
        /// </summary>
        public async Task<bool> ConnectUsb(UsbDeviceDiscoveryResult device)
        {
            try
            {
                LogMessage?.Invoke(Loc.GetText("Log.Knx.ConnectingUsb", device.DisplayName));

                var parameters = UsbConnectorParameters.FromDiscovery(device);
                _bus = new KnxBus(parameters);
                RegisterBusEvents();

                await _bus.ConnectAsync();
                LogMessage?.Invoke(Loc.GetText("Log.Knx.UsbConnected", _bus.ConnectionState));
                return true;
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke(Loc.GetText("Log.Knx.UsbFailed", ex.Message));
                CleanupBus();
                return false;
            }
        }

        /// <summary>断开连接</summary>
        public async Task Disconnect()
        {
            if (_bus != null)
            {
                try
                {
                    LogMessage?.Invoke(Loc.Get("Log.Knx.Disconnecting"));
                    UnregisterBusEvents();
                    await _bus.DisposeAsync();
                }
                catch (Exception ex)
                {
                    LogMessage?.Invoke(Loc.GetText("Log.Knx.DisconnectError", ex.Message));
                }
                finally
                {
                    CleanupBus();
                }
            }
        }

        // ===================== 发送/读取 =====================

        /// <summary>
        /// 写入组地址值
        /// </summary>
        public async Task<bool> WriteGroupValue(string groupAddress, object value, string dptType, string priority = "Low")
        {
            if (!IsConnected) return false;
            SendCount++;
            CountersChanged?.Invoke();
            try
            {
                var ga = GroupAddress.Parse(groupAddress);
                var gv = EncodeValue(value, dptType);
                var prio = ParsePriority(priority);
                await _bus.WriteGroupValueAsync(ga, gv, prio, CancellationToken.None);
                LogMessage?.Invoke(Loc.GetText("Log.Knx.Write", groupAddress, value, dptType));
                return true;
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke(Loc.GetText("Log.Knx.WriteFailed", groupAddress, ex.Message));
                return false;
            }
        }

        /// <summary>
        /// 读取组地址值（发送 Read 请求并等待 Response）
        /// </summary>
        public async Task<GroupValue> ReadGroupValue(string groupAddress, string priority = "Low")
        {
            if (!IsConnected) return null;
            SendCount++;
            CountersChanged?.Invoke();
            try
            {
                var ga = GroupAddress.Parse(groupAddress);
                var prio = ParsePriority(priority);
                var result = await _bus.ReadGroupValueAsync(ga, TimeSpan.FromSeconds(5), prio, CancellationToken.None);
                LogMessage?.Invoke(Loc.GetText("Log.Knx.Read", groupAddress, FormatGroupValue(result, "")));
                return result;
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke(Loc.GetText("Log.Knx.ReadFailed", groupAddress, ex.Message));
                return null;
            }
        }

        /// <summary>
        /// 发送 Read 请求（不等响应）
        /// </summary>
        public async Task<bool> RequestGroupValue(string groupAddress, string priority = "Low")
        {
            if (!IsConnected) return false;
            SendCount++;
            CountersChanged?.Invoke();
            try
            {
                var ga = GroupAddress.Parse(groupAddress);
                var prio = ParsePriority(priority);
                await _bus.RequestGroupValueAsync(ga, prio, CancellationToken.None);
                LogMessage?.Invoke(Loc.GetText("Log.Knx.Request", groupAddress));
                return true;
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke(Loc.GetText("Log.Knx.RequestFailed", groupAddress, ex.Message));
                return false;
            }
        }

        /// <summary>
        /// 发送 Response
        /// </summary>
        public async Task<bool> RespondGroupValue(string groupAddress, object value, string dptType, string priority = "Low")
        {
            if (!IsConnected) return false;
            SendCount++;
            CountersChanged?.Invoke();
            try
            {
                var ga = GroupAddress.Parse(groupAddress);
                var gv = EncodeValue(value, dptType);
                var prio = ParsePriority(priority);
                await _bus.RespondGroupValueAsync(ga, gv, prio, CancellationToken.None);
                LogMessage?.Invoke(Loc.GetText("Log.Knx.Respond", groupAddress, value, dptType));
                return true;
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke(Loc.GetText("Log.Knx.RespondFailed", groupAddress, ex.Message));
                return false;
            }
        }

        // ===================== 设备发现 =====================

        /// <summary>发现网络中的 KNX/IP 设备</summary>
        public async Task<List<IpDeviceDiscoveryResult>> DiscoverIpDevices()
        {
            var results = new List<IpDeviceDiscoveryResult>();
            try
            {
                LogMessage?.Invoke(Loc.Get("Log.Knx.SearchingIp"));
                var discovery = new IpDeviceDiscovery();
                discovery.Timeout = TimeSpan.FromSeconds(5);
                await foreach (var item in discovery.DiscoverAsync(CancellationToken.None))
                    results.Add(item);
                LogMessage?.Invoke(Loc.GetText("Log.Knx.IpFound", results.Count));
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke(Loc.GetText("Log.Knx.SearchFailed", ex.Message));
            }
            return results;
        }

        /// <summary>获取已连接的 USB KNX 设备列表</summary>
        public List<UsbDeviceDiscoveryResult> GetUsbDevices()
        {
            try
            {
                LogMessage?.Invoke(Loc.Get("Log.Knx.EnumeratingUsb"));
                var devices = UsbDeviceDiscovery.GetAttachedUsbDevices();
                var list = devices?.ToList() ?? new List<UsbDeviceDiscoveryResult>();
                LogMessage?.Invoke(Loc.GetText("Log.Knx.UsbEnumerated", list.Count));
                return list;
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke(Loc.GetText("Log.Knx.UsbEnumFailed", ex.Message));
                return new List<UsbDeviceDiscoveryResult>();
            }
        }

        // ===================== 内部方法 =====================

        private void RegisterBusEvents()
        {
            if (_bus == null) return;
            _bus.GroupMessageReceived += OnGroupMessageReceived;
            _bus.ConnectionStateChanged += OnConnectionStateChanged;
        }

        private void UnregisterBusEvents()
        {
            if (_bus == null) return;
            _bus.GroupMessageReceived -= OnGroupMessageReceived;
            _bus.ConnectionStateChanged -= OnConnectionStateChanged;
        }

        private void OnGroupMessageReceived(object sender, GroupEventArgs e)
        {
            // 接收端去重：窗内逐字节相同的报文（外部重传/回声）在此静默丢弃，
            // 不计入 ReceiveCount、不向上触发事件。字段顺序与 TelegramDeduplicator 约定一致。
            string rawHex = BitConverter.ToString(e.Value?.Value ?? Array.Empty<byte>()).Replace("-", string.Empty);
            if (_dedupe.TryAccept(
                    e.SourceAddress.ToString(),
                    e.DestinationAddress.ToString(),
                    e.EventType.ToString(),
                    rawHex,
                    e.MessagePriority.ToString(),
                    e.HopCount))
            {
                return;
            }

            ReceiveCount++;
            CountersChanged?.Invoke();
            GroupMessageReceived?.Invoke(e);
        }

        private void OnConnectionStateChanged(object sender, EventArgs e)
        {
            var state = _bus?.ConnectionState ?? BusConnectionState.Closed;
            ConnectionStateChanged?.Invoke(state.ToString(), state);
        }

        private void CleanupBus()
        {
            _bus = null;
            ConnectionStateChanged?.Invoke("Closed", BusConnectionState.Closed);
        }

        /// <summary>根据 DPT 类型编码值（委托给 DptDecoder）</summary>
        public static GroupValue EncodeValue(object value, string dptType)
        {
            return DptDecoder.Encode(value, dptType);
        }

        /// <summary>DPT 9.x 两字节浮点数编码（EIS5 格式）</summary>
        public static GroupValue EncodeDpt9(double value)
        {
            double v = value * 100.0;
            int exponent = GetExponent(v);
            // sign-magnitude：尾数始终为正幅值，符号位单独处理
            int mantissa = (int)Math.Round(Math.Abs(v) / Math.Pow(2, exponent));
            int signBit = v < 0 ? 0x8000 : 0;

            short val = (short)(signBit | (exponent << 11) | (mantissa & 0x07FF));
            byte b1 = (byte)((val >> 8) & 0xFF);
            byte b2 = (byte)(val & 0xFF);
            return new GroupValue(new byte[] { b1, b2 });
        }

        private static int GetExponent(double value)
        {
            int exp = 0;
            double v = Math.Abs(value);
            while (v >= 2048 && exp < 15)
            {
                v /= 2;
                exp++;
            }
            return exp;
        }

        /// <summary>格式化 GroupValue 用于显示（委托给 DptDecoder）</summary>
        public static string FormatGroupValue(GroupValue gv, string dptType)
        {
            return DptDecoder.Decode(gv, dptType);
        }

        /// <summary>解码 DPT 9.x 两字节浮点数</summary>
        public static double DecodeDpt9(byte[] data)
        {
            if (data == null || data.Length < 2) return 0;
            int raw = (data[0] << 8) | data[1];
            int mantissa = raw & 0x07FF;       // 11-bit 无符号尾数幅值
            int exponent = (raw >> 11) & 0x000F; // 4-bit 无符号指数
            // sign-magnitude：bit 15 = 符号位（0正1负）
            if ((raw & 0x8000) != 0)
                mantissa = -mantissa;
            return (double)mantissa * Math.Pow(2, exponent) / 100.0;
        }

        /// <summary>解析优先级</summary>
        public static MessagePriority ParsePriority(string priority)
        {
            return priority?.ToLowerInvariant() switch
            {
                "system" => MessagePriority.System,
                "alarm" => MessagePriority.Alarm,
                "high" => MessagePriority.High,
                _ => MessagePriority.Low,
            };
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _bus?.Dispose(); } catch { }
            _bus = null;
        }
    }
}
