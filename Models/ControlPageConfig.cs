using System.Collections.Generic;
using Newtonsoft.Json;

namespace KnxDebugger.Models
{
    /// <summary>
    /// 控制页组态配置 —— 一个 Room（功能页）对应一份。
    /// 聚合若干 <see cref="WidgetConfig"/>（画布上的设备控件）。
    /// 持久化到 <c>controlpages.json</c>（见 <see cref="ControlPageService"/>）。
    /// </summary>
    public class ControlPageConfig
    {
        /// <summary>配置唯一 ID（通常等于 SpaceId）</summary>
        [JsonProperty("id")]
        public string Id { get; set; } = System.Guid.NewGuid().ToString();

        /// <summary>关联空间 ID（对应 Room.Id）</summary>
        [JsonProperty("spaceId")]
        public string SpaceId { get; set; }

        /// <summary>页面名称（默认取 Room.Name）</summary>
        [JsonProperty("name", NullValueHandling = NullValueHandling.Ignore)]
        public string Name { get; set; }

        /// <summary>排序（同层级升序）</summary>
        [JsonProperty("sortOrder")]
        public int SortOrder { get; set; }

        /// <summary>背景图路径（可选，绝对或相对）</summary>
        [JsonProperty("backgroundImage", NullValueHandling = NullValueHandling.Ignore)]
        public string BackgroundImage { get; set; }

        /// <summary>画布逻辑宽度（设备无关像素）</summary>
        [JsonProperty("canvasWidth")]
        public double CanvasWidth { get; set; } = 1280;

        /// <summary>画布逻辑高度</summary>
        [JsonProperty("canvasHeight")]
        public double CanvasHeight { get; set; } = 800;

        /// <summary>画布上的设备控件集合</summary>
        [JsonProperty("widgets")]
        public List<WidgetConfig> Widgets { get; set; } = new List<WidgetConfig>();
    }
}
