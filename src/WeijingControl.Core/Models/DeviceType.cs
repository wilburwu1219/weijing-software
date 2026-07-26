namespace WeijingControl.Core.Models
{
    /// <summary>
    /// 设备类型枚举 — 支持 15 类 KNX 设备。
    /// </summary>
    public enum DeviceType
    {
        /// <summary>开关灯</summary>
        Light,
        /// <summary>调光</summary>
        Dimmer,
        /// <summary>色温灯</summary>
        ColorTemp,
        /// <summary>RGB 灯</summary>
        Rgb,
        /// <summary>空调</summary>
        Hvac,
        /// <summary>地暖</summary>
        FloorHeating,
        /// <summary>新风</summary>
        FreshAir,
        /// <summary>背景音乐</summary>
        Music,
        /// <summary>环境检测器（只读）</summary>
        Sensor,
        /// <summary>窗帘</summary>
        Curtain,
        /// <summary>RGBW + 色温灯</summary>
        Rgbcw,
        /// <summary>电表/能耗表</summary>
        Meter,
        /// <summary>风机盘管（温控）</summary>
        FanCoil,
        /// <summary>人体存在传感器（KNX DPT 1.018 Occupancy / Presence）</summary>
        Presence,
        /// <summary>五合一空气质量复合传感器（PM2.5 / CO₂ / VOC / HCHO / 温湿度）</summary>
        AirQuality
    }
}
