using Newtonsoft.Json;
using KnxDebugger.Models;

using DeviceType = WeijingControl.Core.Models.DeviceType;
namespace KnxDebugger.Models
{
    /// <summary>
    /// 设备控件类型 —— 控制页画布上单个控件的表现类别。
    /// 在 WPF 工程内统一引用 <see cref="WeijingControl.Core.Models.DeviceType"/>（DevicePoint 内那个），
    /// 通过 <see cref="WidgetKind.FromDeviceType"/> 做映射，不再新建第三个枚举。
    /// </summary>
    public enum WidgetKind
    {
        /// <summary>开关灯（DPT 1.001 开/关）</summary>
        Light,
        /// <summary>纯开关（无 DeviceType 直接对应，渲染同 Light）</summary>
        Switch,
        /// <summary>调光灯（DPT 5.001 0-100%）</summary>
        DimLight,
        /// <summary>窗帘（DPT 5.001 0-100% 开合度）</summary>
        Curtain,
        /// <summary>空调 / 温控（DPT 20.102 模式）</summary>
        AC,
        /// <summary>只读传感器（温湿度等）</summary>
        Sensor,
        /// <summary>RGB + 色温灯（DPT 232.600）</summary>
        Rgbcw,
        /// <summary>电表 / 能耗表（只读数值）</summary>
        Meter,
        /// <summary>风机盘管（温控）</summary>
        FanCoil,
        /// <summary>人体存在传感器（DPT 1.018）</summary>
        Presence,
        /// <summary>空气质量复合传感器（只读）</summary>
        AirQuality,
        /// <summary>场景按钮（引用场景，无 DevicePoint）</summary>
        Scene
    }

    /// <summary>
    /// 画布上单个设备控件的配置（持久化单元）。
    /// 位置 / 尺寸 / 旋转 / 层级 / 锁定 / 标签 全部走这里；运行时状态在 <c>WidgetViewModel</c> 中。
    /// </summary>
    public class WidgetConfig
    {
        /// <summary>控件唯一 ID</summary>
        [JsonProperty("id")]
        public string Id { get; set; } = System.Guid.NewGuid().ToString();

        /// <summary>关联的设备点位 ID（FK → DevicePoint.Id）；Scene 类可为空</summary>
        [JsonProperty("devicePointId", NullValueHandling = NullValueHandling.Ignore)]
        public string DevicePointId { get; set; }

        /// <summary>控件类别</summary>
        [JsonProperty("kind")]
        public WidgetKind Kind { get; set; } = WidgetKind.Light;

        /// <summary>画布 X 坐标（设备无关像素，未经缩放）</summary>
        [JsonProperty("x")]
        public double X { get; set; }

        /// <summary>画布 Y 坐标</summary>
        [JsonProperty("y")]
        public double Y { get; set; }

        /// <summary>控件宽度（设计尺寸，未经缩放）</summary>
        [JsonProperty("width")]
        public double Width { get; set; } = 160;

        /// <summary>控件高度</summary>
        [JsonProperty("height")]
        public double Height { get; set; } = 120;

        /// <summary>旋转角度（度）</summary>
        [JsonProperty("rotation")]
        public double Rotation { get; set; }

        /// <summary>Z 层级（越大越靠上）</summary>
        [JsonProperty("zIndex")]
        public int ZIndex { get; set; }

        /// <summary>显示标签（默认取设备名）</summary>
        [JsonProperty("label", NullValueHandling = NullValueHandling.Ignore)]
        public string Label { get; set; }

        /// <summary>是否锁定（设计模式不可拖动）</summary>
        [JsonProperty("locked")]
        public bool Locked { get; set; }

        /// <summary>
        /// 从 WPF 的 <see cref="DeviceType"/> 映射到 <see cref="WidgetKind"/>。
        /// 覆盖全部 15 类设备，未显式列出的归并为合理类别。
        /// </summary>
        public static WidgetKind FromDeviceType(DeviceType type)
        {
            switch (type)
            {
                case DeviceType.Light:
                    return WidgetKind.Light;
                case DeviceType.Dimmer:
                    return WidgetKind.DimLight;
                case DeviceType.ColorTemp:
                    return WidgetKind.DimLight;
                case DeviceType.Rgb:
                    return WidgetKind.Rgbcw;
                case DeviceType.Hvac:
                    return WidgetKind.AC;
                case DeviceType.FloorHeating:
                    return WidgetKind.AC;
                case DeviceType.FreshAir:
                    return WidgetKind.FanCoil;
                case DeviceType.Music:
                    return WidgetKind.Light;
                case DeviceType.Sensor:
                    return WidgetKind.Sensor;
                case DeviceType.Curtain:
                    return WidgetKind.Curtain;
                case DeviceType.Rgbcw:
                    return WidgetKind.Rgbcw;
                case DeviceType.Meter:
                    return WidgetKind.Meter;
                case DeviceType.FanCoil:
                    return WidgetKind.FanCoil;
                case DeviceType.Presence:
                    return WidgetKind.Presence;
                case DeviceType.AirQuality:
                    return WidgetKind.AirQuality;
                default:
                    return WidgetKind.Light;
            }
        }
    }
}
