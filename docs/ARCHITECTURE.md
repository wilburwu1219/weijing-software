# KNX 智能照明中控软件 — 系统架构设计

> **架构师**: 高见远 (Gao)  
> **项目路径**: `knx-debugger-wpf/`  
> **技术栈**: C# WPF .NET 8 + Falcon SDK 6.1.6264 + Newtonsoft.Json  
> **约束**: 纯 WPF 原生控件、JSON 文件持久化、沿用现有 i18n 方案与深色蓝白配色

---

## Part A: System Design

### 1. 实现方案 + 框架选型

#### 1.1 整体架构策略

现有应用是一个单窗口架构：所有 UI 面板（5 个 StackPanel）和逻辑都在 `MainWindow.xaml`（670 行）和 `MainWindow.xaml.cs`（800 行）中。PRD 要求新增 5 个业务模块并重构导航，如果继续堆叠在 MainWindow 中将导致文件膨胀到不可维护。

**核心重构策略：Shell + UserControl 页面化**

```
MainWindow (Shell)
├── 顶部状态栏 (40px) — 连接状态、收发计数、时钟、语言切换
├── 左侧导航栏 (180px) — 6 主导航 + 调试工具可展开子菜单
├── ContentControl (内容区) — 承载当前页面 UserControl
└── 底部日志栏 (120px) — 系统日志实时显示
```

- **MainWindow 降级为薄壳**：仅保留导航逻辑、服务初始化、页面切换、全局状态栏
- **每个页面独立为 UserControl**：XAML + code-behind 自包含，通过构造函数注入服务
- **样式提取到 `Resources/MainStyles.xaml`**：从 MainWindow.xaml 的 Window.Resources 提取到独立 ResourceDictionary，在 App.xaml 中 MergedDictionaries 全局合并，所有 UserControl 均可通过 `StaticResource` 引用

#### 1.2 关键技术决策

| 决策点 | 方案 | 理由 |
|--------|------|------|
| **架构模式** | Code-behind + Service 层（非 MVVM） | 沿用现有代码风格，不引入 MVVM 框架，降低工程师学习成本 |
| **页面承载** | ContentControl + UserControl 切换 | 比 Frame 导航更轻量，无导航历史开销；比 Visibility 切换更干净（只有当前页在视觉树中） |
| **页面实例化** | 启动时全部创建并缓存 | 页面数有限（10 个），内存开销可忽略；避免重复创建/销毁带来的状态丢失 |
| **服务共享** | 构造函数注入 | MainWindow 创建所有服务实例，通过页面构造函数传入；简单直观，无需 DI 容器 |
| **实时状态同步** | 事件驱动 + INotifyPropertyChanged | KnxService.GroupMessageReceived → StatusManager 匹配点位 → DevicePoint.CurrentValue 赋值 → UI 自动刷新 |
| **定时任务** | DispatcherTimer 每分钟轮询 | 精度足够（秒级），不引入 Quartz 等调度框架；OnTimerTick 中遍历所有启用的 ScheduleTask 检查是否匹配 |
| **历史数据存储** | 内存缓存 + 按天 JSON 文件批量刷写 | 避免每条记录都写文件；缓存达到阈值或定时器触发时批量 Flush |
| **折线图** | Canvas + Polyline 自绘 | 不引入图表库（约束要求）；支持多曲线叠加、坐标轴标注 |
| **日志系统** | LogService 统一管理 | 替代现有 MainWindow.Log() 方法；LogService 订阅 KnxService.LogMessage 自动捕获总线日志；同时供 LogPage 和底部日志栏消费 |
| **收发计数** | KnxService 内部维护 | SendCount/ReceiveCount 属性 + CountersChanged 事件；MainWindow 订阅更新状态栏 |

#### 1.3 导航重构方案

**导航结构**（左侧导航栏）：

```
💡 控制页面          (Tag="control")     — 默认选中
📍 设备点位          (Tag="points")
⏰ 任务管理          (Tag="tasks")
📊 历史数据          (Tag="history")
📋 日志管理          (Tag="logs")
🔧 调试工具 ▶/▼     (Tag="debug-toggle") — 点击展开/折叠
   🔗 连接管理       (Tag="connection")
   📡 总线监测       (Tag="monitor")
   🎯 指令面板       (Tag="commands")
   ⚡ 快捷发送       (Tag="quicksend")
   🔍 设备扫描       (Tag="scan")
```

**实现方式**：
- 主导航按钮：`Style="{StaticResource NavButton}"` / `NavButtonActive`
- 调试工具展开/折叠：ToggleButton 或 Button + 子 StackPanel Visibility 切换
- 页面切换：`contentArea.Content = _pages[pageKey]`
- 导航高亮：切换时重置所有按钮 Style，激活目标按钮

#### 1.4 设备类型控件渲染策略

控制页面的设备卡片根据 `DeviceType` 渲染不同控件。使用 `DataTemplate` 选择器或在 code-behind 中动态创建控件：

| DeviceType | 控件 | 参数 |
|------------|------|------|
| Light | ToggleButton（大圆形开/关） | DPT 1.001，值 "1"/"0" |
| Dimmer | Slider(0-100) + TextBlock | DPT 5.001，防抖 300ms |
| ColorTemp | Slider(2700-6500) + 标识 | DPT 5.001，值映射 0-255 |
| Rgb | Border 色块 + Popup 颜色选择器 | DPT 232.600，值 "R,G,B" |
| Hvac | 5 个模式按钮组 | DPT 20.102，值=模式名/编号 |
| FloorHeating | Slider(16-30°C) + 数值 | DPT 9.001 |
| FreshAir | 档位按钮组(1/2/3/Auto) | DPT 5.001 |
| Music | ComboBox(音源) + Slider(0-100%) | DPT 5.001（音量），DPT 1.001（音源切换） |
| Sensor | TextBlock 只读 + 单位 | 只读，无控制地址 |
| Curtain | Slider(0-100%) + 开/关按钮 | DPT 5.001 |

> **DeviceCard UserControl**：统一的设备卡片容器（200×160），内部根据 DeviceType 加载对应控件模板。通过 code-behind 的 `RenderControl(DevicePoint)` 方法动态构建控件树。

---

### 2. 文件列表及相对路径

> `[新增]` = 新建文件，`[修改]` = 修改现有文件，`[无修改]` = 保持不变

#### 2.1 项目基础设施

| 文件路径 | 状态 | 说明 |
|----------|------|------|
| `KnxDebugger.csproj` | [无修改] | 无需新增 NuGet 包 |
| `App.xaml` | [修改] | 添加 `MainStyles.xaml` 到 MergedDictionaries |
| `App.xaml.cs` | [修改] | 在 OnStartup 中初始化 LogService 并订阅 KnxService（或委托给 MainWindow） |
| `MainWindow.xaml` | [修改] | 重构为薄壳：导航栏 + ContentControl + 状态栏；移除内联样式和面板 XAML |
| `MainWindow.xaml.cs` | [修改] | 服务初始化、页面创建与缓存、导航逻辑、全局状态栏更新 |
| `Resources/MainStyles.xaml` | [新增] | 从 MainWindow.xaml 提取的所有样式（NavButton/PrimaryButton/CardBorder/HeaderLabel/DataGridStyle/InputBox/InputCombo 等） |

#### 2.2 数据模型（Models/）

| 文件路径 | 状态 | 说明 |
|----------|------|------|
| `Models/DevicePoint.cs` | [新增] | DeviceType 枚举 + DevicePoint 类（INotifyPropertyChanged） |
| `Models/ScheduleTask.cs` | [新增] | TriggerType 枚举 + TaskAction 类 + ScheduleTask 类（INotifyPropertyChanged） |
| `Models/Scene.cs` | [新增] | Scene 类（INotifyPropertyChanged），引用 TaskAction |
| `Models/HistoryRecord.cs` | [新增] | HistoryRecord 类 |
| `Models/LogEntry.cs` | [新增] | LogCategory 枚举 + LogLevel 枚举 + LogEntry 类（INotifyPropertyChanged） |

#### 2.3 服务层（Services/）

| 文件路径 | 状态 | 说明 |
|----------|------|------|
| `Services/KnxService.cs` | [修改] | 新增 SendCount/ReceiveCount 属性 + CountersChanged 事件（在发送/接收方法中递增） |
| `Services/ExecutionEngine.cs` | [无修改] | 现有指令执行引擎保持不变 |
| `Services/DptDecoder.cs` | [无修改] | DPT 编解码保持不变 |
| `Services/Loc.cs` | [无修改] | 国际化 helper 保持不变 |
| `Services/DevicePointService.cs` | [新增] | 设备点位 CRUD + JSON 持久化 + 按状态地址查找 |
| `Services/ScheduleService.cs` | [新增] | 定时任务/场景管理 + DispatcherTimer 轮询 + 动作执行 |
| `Services/HistoryService.cs` | [新增] | 历史记录写入/查询/导出 + 按天 JSON 文件存储 |
| `Services/LogService.cs` | [新增] | 统一日志管理 + 筛选 + 导出 + 订阅 KnxService.LogMessage |
| `Services/StatusManager.cs` | [新增] | 订阅总线报文 → 匹配点位 → 更新状态 → 记录历史 |

#### 2.4 视图层 — 新增业务页面（Views/）

| 文件路径 | 状态 | 说明 |
|----------|------|------|
| `Views/ControlPage.xaml` + `.cs` | [新增] | 控制页面：按区域分组的设备卡片网格 |
| `Views/DevicePointsPage.xaml` + `.cs` | [新增] | 设备点位管理：DataGrid 增删改查 + 筛选 |
| `Views/TaskPage.xaml` + `.cs` | [新增] | 任务管理：定时任务 Tab + 场景管理 Tab |
| `Views/HistoryPage.xaml` + `.cs` | [新增] | 历史数据：查询 + 折线图 + 记录列表 |
| `Views/LogPage.xaml` + `.cs` | [新增] | 日志管理：筛选 + 着色 + 导出 |

#### 2.5 视图层 — 调试工具页面迁移（Views/）

> 从 MainWindow.xaml 中提取现有 5 个面板为独立 UserControl，UI 保持不变。

| 文件路径 | 状态 | 说明 |
|----------|------|------|
| `Views/ConnectionPage.xaml` + `.cs` | [新增] | 连接管理（IP 隧道/路由/USB） |
| `Views/MonitorPage.xaml` + `.cs` | [新增] | 总线监测（DataGrid + 筛选 + CSV 导出） |
| `Views/CommandsPage.xaml` + `.cs` | [新增] | 指令面板（DataGrid + 执行引擎控制） |
| `Views/QuickSendPage.xaml` + `.cs` | [新增] | 快捷发送（含 QuickSendHistory 类迁移到此文件） |
| `Views/ScanPage.xaml` + `.cs` | [新增] | 设备扫描（含 DeviceInfo 类迁移到此文件） |

#### 2.6 视图层 — 共享控件（Views/Controls/）

| 文件路径 | 状态 | 说明 |
|----------|------|------|
| `Views/Controls/DeviceCard.xaml` + `.cs` | [新增] | 设备卡片 UserControl，根据 DeviceType 渲染对应控件 |
| `Views/Controls/TrendChart.xaml` + `.cs` | [新增] | 趋势折线图 UserControl（Canvas + Polyline 自绘） |

#### 2.7 国际化资源（Resources/）

| 文件路径 | 状态 | 说明 |
|----------|------|------|
| `Resources/Strings.zh-CN.xaml` | [修改] | 新增约 80 个 key（导航/控制/点位/任务/历史/日志/设备类型） |
| `Resources/Strings.en-US.xaml` | [修改] | 同步新增对应英文翻译 |

#### 2.8 文件统计

- 新增文件：28 个（含 .xaml + .cs 配对）
- 修改文件：7 个
- 无修改文件：4 个（ExecutionEngine, DptDecoder, Loc, KnxDebugger.csproj）
- **总计涉及**：39 个文件

---

### 3. 数据结构和接口（类图）

> 完整类图见 `docs/class-diagram.mermaid`，以下为文字描述。

#### 3.1 核心数据模型

**DevicePoint**（设备点位，INotifyPropertyChanged）
```csharp
public class DevicePoint : INotifyPropertyChanged
{
    public string Id { get; set; }              // GUID
    public string Name { get; set; }
    public DeviceType DeviceType { get; set; }   // 10 类枚举
    public string ControlAddress { get; set; }   // 控制组地址 "1/1/1"
    public string StatusAddress { get; set; }    // 状态组地址（可空）
    public string DptType { get; set; }          // "DPT 1.001 (Switch)"
    public string Area { get; set; }
    public string Room { get; set; }
    public bool Enabled { get; set; }
    public string CurrentValue { get; set; }     // 运行时状态，[JsonIgnore] 不持久化
    // INotifyPropertyChanged 实现
}
```

**ScheduleTask**（定时任务，INotifyPropertyChanged）
```csharp
public class ScheduleTask : INotifyPropertyChanged
{
    public string Id { get; set; }
    public string Name { get; set; }
    public TriggerType TriggerType { get; set; }  // Daily/Weekly/Once
    public string TriggerTime { get; set; }       // "HH:mm:ss" 或 "yyyy-MM-dd HH:mm:ss"
    public int[] Weekdays { get; set; }           // Weekly 时 [0=周日..6=周六]
    public bool Enabled { get; set; }
    public List<TaskAction> Actions { get; set; }
    public string NextTriggerTime { get; set; }   // [JsonIgnore] 运行时计算
}
```

**Scene**（场景）
```csharp
public class Scene : INotifyPropertyChanged
{
    public string Id { get; set; }
    public string Name { get; set; }
    public List<TaskAction> Actions { get; set; }
}
```

**TaskAction**（任务/场景动作）
```csharp
public class TaskAction
{
    public string PointId { get; set; }       // 关联 DevicePoint.Id
    public string PointName { get; set; }     // 冗余显示用
    public string TargetValue { get; set; }   // 目标值
}
```

**HistoryRecord**（历史记录）
```csharp
public class HistoryRecord
{
    public string Timestamp { get; set; }     // "yyyy-MM-dd HH:mm:ss"
    public string PointName { get; set; }
    public string GroupAddress { get; set; }
    public string Value { get; set; }          // 解码后的可读值
    public string DptType { get; set; }
    public string DeviceType { get; set; }
}
```

**LogEntry**（日志条目，INotifyPropertyChanged）
```csharp
public class LogEntry : INotifyPropertyChanged
{
    public string Timestamp { get; set; }      // "HH:mm:ss"
    public LogCategory Category { get; set; }  // System / Bus
    public LogLevel Level { get; set; }        // Info / Warning / Error
    public string Message { get; set; }
}
```

#### 3.2 服务接口

**DevicePointService**
```csharp
public class DevicePointService
{
    public List<DevicePoint> Points { get; }
    public event Action PointsChanged;

    public DevicePoint GetById(string id);
    public List<DevicePoint> GetByArea(string area);
    public List<string> GetAreas();              // 去重的区域列表
    public DevicePoint FindByStatusAddress(string groupAddress);
    public void Add(DevicePoint point);
    public void Update(DevicePoint point);
    public void Remove(string id);
    public void Load();                          // 从 config/device_points.json 加载
    public void Save();                          // 保存到 config/device_points.json
    public void ImportJson(string filePath);
    public void ExportJson(string filePath);
}
```

**ScheduleService**
```csharp
public class ScheduleService
{
    public List<ScheduleTask> Tasks { get; }
    public List<Scene> Scenes { get; }
    public event Action<ScheduleTask> TaskTriggered;

    public void AddTask(ScheduleTask task);
    public void RemoveTask(string id);
    public void AddScene(Scene scene);
    public void RemoveScene(string id);
    public void ExecuteTask(ScheduleTask task);  // 立即执行
    public void ExecuteScene(Scene scene);       // 一键调用
    public string GetNextTriggerTime(ScheduleTask task);
    public void Start();                         // 启动 DispatcherTimer
    public void Stop();
    public void Load();                          // 从 config/schedules.json + config/scenes.json
    public void Save();
}
```

**HistoryService**
```csharp
public class HistoryService
{
    public void Record(HistoryRecord record);
    public List<HistoryRecord> Query(string pointName, string area,
                                      DateTime start, DateTime end);
    public void ExportCsv(string filePath, List<HistoryRecord> records);
    // 内部：内存缓存 + 按天 JSON 文件 (history/YYYY-MM-DD.json)
}
```

**LogService**
```csharp
public class LogService
{
    public ObservableCollection<LogEntry> Logs { get; }
    public event Action<LogEntry> OnLogAdded;

    public void Log(LogCategory category, LogLevel level, string message);
    public void OnKnxLog(string message);        // KnxService.LogMessage 回调
    public List<LogEntry> Filter(LogCategory? cat, LogLevel? lvl,
                                  DateTime start, DateTime end, string keyword);
    public void Export(string filePath, List<LogEntry> entries);
    public void Clear();
}
```

**StatusManager**
```csharp
public class StatusManager
{
    public void Start();   // 订阅 KnxService.GroupMessageReceived
    public void Stop();    // 取消订阅
    // 内部 OnGroupMessageReceived:
    //   1. FindByStatusAddress(destAddr)
    //   2. DptDecoder.Decode(value, point.DptType)
    //   3. point.CurrentValue = decodedValue（触发 UI 绑定刷新）
    //   4. HistoryService.Record(...)
    //   5. LogService.Log(System, Info, "状态更新: ...")
}
```

**KnxService**（修改部分）
```csharp
// 新增属性和事件
public int SendCount { get; private set; }
public int ReceiveCount { get; private set; }
public event Action CountersChanged;

// 在 WriteGroupValue / RequestGroupValue / RespondGroupValue 方法开头:
//   SendCount++;
//   CountersChanged?.Invoke();

// 在 OnGroupMessageReceived 方法中:
//   ReceiveCount++;
//   CountersChanged?.Invoke();
```

---

### 4. 程序调用流程（关键时序）

> 完整时序图见 `docs/sequence-diagram.mermaid`，以下为文字摘要。

#### 4.1 控制页面下发控制指令

```
用户操作卡片控件
  → ControlPage.OnCardControl(point, value)
    → 检查 _knx.IsConnected（未连接则禁用控件 + 提示）
    → _knx.WriteGroupValue(point.ControlAddress, value, point.DptType, "Low")
      → KnxService: DptDecoder.Encode(value, dptType) → GroupValue
      → KnxService: SendCount++, CountersChanged 事件
      → KnxService: _bus.WriteGroupValueAsync(ga, gv, prio, ct)
      → KnxService: LogMessage 事件 → LogService.OnKnxLog → LogEntry(Bus, Info)
      → 返回 true/false
    → ControlPage: 乐观更新卡片显示
```

#### 4.2 总线报文 → 状态更新 → 历史记录

```
KNX 总线报文到达
  → KnxService.OnGroupMessageReceived
    → ReceiveCount++, CountersChanged 事件
    → GroupMessageReceived 事件（多播）
      ├→ StatusManager.OnGroupMessageReceived(e)
      │    → DevicePointService.FindByStatusAddress(e.DestinationAddress)
      │    → 若匹配到 DevicePoint:
      │       → DptDecoder.Decode(e.Value, point.DptType) → 解码值
      │       → point.CurrentValue = 解码值（INotifyPropertyChanged → UI 自动刷新）
      │       → HistoryService.Record(HistoryRecord{...})
      │         → 添加到内存缓存
      │         → 达到阈值或定时 → FlushToFile → history/YYYY-MM-DD.json
      │       → LogService.Log(System, Info, "状态更新")
      │    → 若无匹配: 忽略
      └→ MonitorPage.OnGroupMessageReceived(e)
           → 构建 BusLogEntry → 添加到 DataGrid
```

#### 4.3 定时任务触发

```
DispatcherTimer 每分钟 Tick
  → ScheduleService.OnTimerTick
    → 遍历所有 Enabled 的 ScheduleTask
      → ShouldTrigger(task, now):
          Daily: 当前 HH:mm:ss == task.TriggerTime
          Weekly: now.DayOfWeek 匹配 Weekdays[] 且 HH:mm:ss 匹配
          Once: 完整日期时间匹配（匹配后自动禁用）
    → 若匹配:
      → LogService.Log(System, Info, "定时任务触发: task.Name")
      → TaskTriggered 事件（通知 UI 更新）
      → 遍历 task.Actions:
          → DevicePointService.GetById(action.PointId) → DevicePoint
          → KnxService.WriteGroupValue(point.ControlAddress, action.TargetValue, point.DptType)
      → 更新 task.NextTriggerTime
```

#### 4.4 场景一键调用

```
用户点击场景"一键调用"
  → TaskPage.CallScene(scene)
    → ScheduleService.ExecuteScene(scene)
      → LogService.Log(System, Info, "场景调用: scene.Name")
      → 遍历 scene.Actions（按列表顺序）:
          → DevicePointService.GetById(action.PointId) → DevicePoint
          → KnxService.WriteGroupValue(point.ControlAddress, action.TargetValue, point.DptType)
          → P0: 固定 50ms 间隔；P2: 可配置延迟
      → 返回完成
```

#### 4.5 应用初始化流程

```
App.OnStartup
  → Loc.SetLanguage(zh-CN) [现有]
  → MainWindow 构造函数:
    → 创建 KnxService [现有]
    → 创建 LogService, 订阅 KnxService.LogMessage
    → 创建 DevicePointService, Load()
    → 创建 HistoryService
    → 创建 StatusManager(knx, devicePoints, history, logger)
    → 创建 ScheduleService(knx, devicePoints, logger), Load(), Start()
    → 创建 ExecutionEngine(knx) [现有]
    → 创建所有页面 UserControl（构造函数注入服务），缓存到 _pages
    → StatusManager.Start()
    → 显示默认页面: ShowPage("control")
    → 启动时钟 DispatcherTimer [现有]
    → LoadSettings()（语言、IP 设置）
```

---

### 5. 待明确事项

| # | 问题 | 当前假设 | 影响范围 |
|---|------|----------|----------|
| 1 | 背景音乐的"音源选择"具体含义 | 假设为多个 DPT 1.001 开关点位（每路音源一个开关），音量为 DPT 5.001 百分比。Music 类型设备需额外配置音源开关地址列表。P0 简化为：音源用 ComboBox 选择（值 1-4），音量用 Slider。 | ControlPage, DevicePoint |
| 2 | 环境检测器 CO2 浓度的 DPT | 统一用 DPT 9.x 两字节浮点。Sensor 类型支持多个子值（温度/湿度/CO2/照度），P0 简化为单值显示（一个 Sensor 点位对应一个状态地址）。若需多值，用户配置多个 Sensor 点位。 | DevicePoint, ControlPage |
| 3 | 历史数据折线图交互需求 | P0 用 Canvas+Polyline 自绘基础折线图（多曲线、坐标轴、图例）；P1 支持时间轴缩放；若交互需求高，P2 评估引入 OxyPlot（仅 NuGet 包，非 UI 框架）。 | HistoryPage, TrendChart |
| 4 | 定时任务应用关闭后是否生效 | P0 仅支持应用运行时定时触发（DispatcherTimer）。关闭即停止。P2 可考虑后台服务/开机自启。 | ScheduleService |
| 5 | 历史数据存储量与性能 | P0 按天分文件 + 内存缓存（每 5 秒或 100 条批量刷写）。假设典型项目 50-100 点位、报文频率每分钟数条。若设备数量多且报文频繁，P2 增加自动清理（保留最近 N 天）。 | HistoryService |
| 6 | 调光/色温滑条防抖延迟 | 默认 300ms 防抖（Slider 的 Thumb.DragCompleted 事件触发发送，拖动过程中不发送）。 | ControlPage, DeviceCard |
| 7 | 区域/房间层级结构 | P0 用扁平字段（Area + Room 字符串），控制页面按 Area 分组。P2 支持区域树形管理。 | DevicePoint, ControlPage |
| 8 | 场景调用动作间隔 | P0 场景动作按列表顺序依次下发，固定 50ms 间隔。P2-2 支持可配置延迟。 | ScheduleService |
| 9 | 项目命名空间 | PRD 建议 `knx_lighting_control`，但现有代码全在 `KnxDebugger` 命名空间。为避免大规模重命名和破坏性变更，**保持 `KnxDebugger` 命名空间不变**，仅更新窗口标题为"KNX 智能照明中控软件"。 | 全局 |
| 10 | Music 类型的多地址需求 | 当前 DevicePoint 只有 ControlAddress + StatusAddress 两个字段。Music 需要音源切换地址 + 音量控制地址。P0 方案：ControlAddress 存音量地址，音源用固定值列表（1-4）写入同一地址；或用户配置两个 Music 点位（一个开关型音源、一个百分比音量）。需确认。 | DevicePoint |

---

## Part B: Task Decomposition

### 6. 依赖包列表

**无需新增任何 NuGet 包。** 现有依赖完全满足需求：

| 包 | 版本 | 用途 | 状态 |
|----|------|------|------|
| `Knx.Falcon.Sdk` | 6.1.6264 | KNX 总线通信 | 已有 |
| `log4net` | 2.0.15 | 底层日志（Falcon SDK 依赖） | 已有 |
| `Newtonsoft.Json` | 13.0.3 | JSON 序列化/反序列化 | 已有 |

> 折线图使用 WPF 原生 Canvas + Polyline，不引入 OxyPlot/LiveCharts。  
> 定时任务使用 WPF DispatcherTimer，不引入 Quartz。  
> 页面导航使用 ContentControl，不引入 Prism/CommunityToolkit.Mvvm。

---

### 7. 任务列表（有序、含依赖关系）

#### T01: 项目基础设施 + 数据模型 + 样式提取

| 项 | 内容 |
|----|------|
| **Task ID** | T01 |
| **Task Name** | 项目基础设施 + 数据模型 + 样式提取 |
| **Priority** | P0 |
| **Dependencies** | 无（基础任务） |
| **Source Files** | `App.xaml` [修改], `App.xaml.cs` [修改], `MainWindow.xaml` [修改], `MainWindow.xaml.cs` [修改], `KnxDebugger.csproj` [无修改], `Resources/MainStyles.xaml` [新增], `Resources/Strings.zh-CN.xaml` [修改], `Resources/Strings.en-US.xaml` [修改], `Models/DevicePoint.cs` [新增], `Models/ScheduleTask.cs` [新增], `Models/Scene.cs` [新增], `Models/HistoryRecord.cs` [新增], `Models/LogEntry.cs` [新增] |
| **描述** | 1. 创建 `MainStyles.xaml`，从 MainWindow.xaml 提取所有样式定义（NavButton/NavButtonActive/PrimaryButton/DangerButton/SuccessButton/InputBox/InputCombo/CardBorder/LabelText/HeaderLabel/DataGridStyle/DataGridHeaderStyle/StatusDot 及全局 ComboBoxItem 样式）。  
2. 修改 `App.xaml`，在 Application.Resources.MergedDictionaries 中合并 MainStyles.xaml。  
3. 重构 `MainWindow.xaml` 为薄壳：顶部状态栏 + 左侧导航栏（6 主导航 + 调试工具可展开子菜单）+ ContentControl 内容区 + 底部日志栏。移除所有内联面板 XAML 和样式定义。  
4. 重构 `MainWindow.xaml.cs`：服务字段声明（KnxService/LogService/DevicePointService/HistoryService/ScheduleService/StatusManager/ExecutionEngine）、页面字典 `_pages`、导航逻辑 `ShowPage(string)`、`ToggleDebugNav()`、全局状态栏更新（连接状态/收发计数/时钟/语言切换）、`SaveSettings`/`LoadSettings`（保留语言和 IP 设置）。**注意**：此阶段服务和方法可以先写框架/桩代码，具体实现在 T02 中完成。  
5. 创建所有数据模型文件（DevicePoint/ScheduleTask/Scene/HistoryRecord/LogEntry），含枚举定义和 INotifyPropertyChanged 实现。  
6. 在 `Strings.zh-CN.xaml` 和 `Strings.en-US.xaml` 中新增约 80 个 i18n key（导航/控制/点位/任务/历史/日志/设备类型/通用按钮）。  
7. `KnxDebugger.csproj` 无需修改（WPF 自动将 Views/ 下的 .xaml 作为 Page 编译）。 |

#### T02: 服务层实现

| 项 | 内容 |
|----|------|
| **Task ID** | T02 |
| **Task Name** | 服务层实现（DevicePoint/Schedule/History/Log/StatusManager + KnxService 修改） |
| **Priority** | P0 |
| **Dependencies** | T01（需要数据模型） |
| **Source Files** | `Services/KnxService.cs` [修改], `Services/DevicePointService.cs` [新增], `Services/ScheduleService.cs` [新增], `Services/HistoryService.cs` [新增], `Services/LogService.cs` [新增], `Services/StatusManager.cs` [新增] |
| **描述** | 1. **KnxService.cs 修改**：新增 `SendCount`/`ReceiveCount` 属性和 `CountersChanged` 事件。在 `WriteGroupValue`/`RequestGroupValue`/`RespondGroupValue` 方法开头递增 SendCount；在 `OnGroupMessageReceived` 中递增 ReceiveCount。触发 CountersChanged 事件。  
2. **DevicePointService.cs**：管理 `List<DevicePoint>`，提供 CRUD/查询/按状态地址查找。JSON 持久化到 `%LOCALAPPDATA%/KnxDebugger/config/device_points.json`。Load/Save/ImportJson/ExportJson 方法。PointsChanged 事件通知 UI 刷新。  
3. **ScheduleService.cs**：管理 `List<ScheduleTask>` 和 `List<Scene>`。DispatcherTimer 每分钟 Tick 检查任务匹配（Daily/Weekly/Once）。ExecuteTask/ExecuteScene 方法遍历 Actions 调用 KnxService.WriteGroupValue。JSON 持久化到 `config/schedules.json` 和 `config/scenes.json`。  
4. **HistoryService.cs**：Record 方法接收 HistoryRecord，添加到内存缓存（Dictionary<dateStr, List<HistoryRecord>>）。每 5 秒或 100 条批量 Flush 到 `history/YYYY-MM-DD.json`。Query 方法按日期范围加载文件并筛选。ExportCsv 方法导出 CSV。  
5. **LogService.cs**：ObservableCollection<LogEntry> 日志列表。Log 方法创建 LogEntry 并添加到集合（限制最大 5000 条）。OnKnxLog 方法作为 KnxService.LogMessage 回调，推断级别（含"失败"/"Failed"→Error，含"警告"/"Warning"→Warning，否则 Info）。Filter 方法支持按类型/级别/时间/关键词筛选。Export 方法导出文本文件。  
6. **StatusManager.cs**：Start 方法订阅 KnxService.GroupMessageReceived。OnGroupMessageReceived 中：FindByStatusAddress → DptDecoder.Decode → 更新 DevicePoint.CurrentValue → HistoryService.Record → LogService.Log。  
7. 在 MainWindow.xaml.cs 中完善服务初始化代码（T01 中写的桩代码替换为真实实现）。 |

#### T03: 控制页面 + 设备点位 + 设备卡片控件

| 项 | 内容 |
|----|------|
| **Task ID** | T03 |
| **Task Name** | 控制页面 + 设备点位管理 + 设备卡片控件 |
| **Priority** | P0 |
| **Dependencies** | T01, T02 |
| **Source Files** | `Views/ControlPage.xaml` [新增], `Views/ControlPage.xaml.cs` [新增], `Views/DevicePointsPage.xaml` [新增], `Views/DevicePointsPage.xaml.cs` [新增], `Views/Controls/DeviceCard.xaml` [新增], `Views/Controls/DeviceCard.xaml.cs` [新增] |
| **描述** | 1. **DeviceCard.xaml/cs**：200×160 卡片 UserControl。属性：DevicePoint, KnxService, IsConnected。根据 DeviceType 渲染控件：Light→ToggleButton, Dimmer→Slider(0-100), ColorTemp→Slider(2700-6500), Rgb→色块+Popup颜色选择器, Hvac→5按钮组, FloorHeating→Slider(16-30), FreshAir→档位按钮组, Music→ComboBox+Slider, Sensor→TextBlock只读, Curtain→Slider(0-100)+开关按钮。控件值变化时调用 KnxService.WriteGroupValue。订阅 DevicePoint.PropertyChanged 刷新 CurrentValue 显示。未连接时控件禁用。  
2. **ControlPage.xaml/cs**：顶部标题+区域筛选下拉。主体按区域分组的 CardBorder 容器，内含 WrapPanel 放置 DeviceCard。订阅 DevicePointService.PointsChanged 刷新卡片布局。订阅 KnxService.ConnectionStateChanged 更新连接状态（未连接时显示提示+前往连接按钮）。P1: 区域全部开/关快捷操作。  
3. **DevicePointsPage.xaml/cs**：顶部操作按钮组（添加/删除/导入/导出/读取选中值）。筛选栏（区域下拉+类型下拉+名称搜索）。DataGrid 列：启用/名称/类型/控制地址/状态地址/DPT/区域/房间/操作。行内编辑支持。DataGrid 绑定 DevicePointService.Points。添加/删除调用 DevicePointService 方法。读取选中值调用 KnxService.RequestGroupValue。导入/导出调用 DevicePointService.ImportJson/ExportJson。 |

#### T04: 任务管理 + 历史数据 + 日志管理 + 趋势图控件

| 项 | 内容 |
|----|------|
| **Task ID** | T04 |
| **Task Name** | 任务管理 + 历史数据 + 日志管理 + 趋势图控件 |
| **Priority** | P0 |
| **Dependencies** | T01, T02 |
| **Source Files** | `Views/TaskPage.xaml` [新增], `Views/TaskPage.xaml.cs` [新增], `Views/HistoryPage.xaml` [新增], `Views/HistoryPage.xaml.cs` [新增], `Views/LogPage.xaml` [新增], `Views/LogPage.xaml.cs` [新增], `Views/Controls/TrendChart.xaml` [新增], `Views/Controls/TrendChart.xaml.cs` [新增] |
| **描述** | 1. **TrendChart.xaml/cs**：Canvas + Polyline 自绘折线图。输入：List<(string seriesName, Color color, List<(DateTime time, double value)> points)>。自动计算 Y 轴范围、X 轴时间刻度。绘制坐标轴线条、刻度标签、多条 Polyline、图例。无数据时显示空状态 TextBlock。  
2. **TaskPage.xaml/cs**：TabControl 两个 Tab。定时任务 Tab：操作栏（添加/删除/导入/导出）+ DataGrid（启用/名称/触发类型/触发时间/下次触发时间/动作数/立即执行）+ 选中任务的动作明细编辑区（DataGrid: 点位名称+目标值，可增删）。场景管理 Tab：操作栏 + 左侧场景 ListBox + 右侧动作明细编辑 + "一键调用"按钮。调用 ScheduleService 的 CRUD/Execute 方法。  
3. **HistoryPage.xaml/cs**：顶部查询条件栏（设备下拉/区域下拉/日期范围/查询按钮/导出CSV）。上半部 TrendChart 折线图区域。下半部 DataGrid 记录列表（时间戳/设备名/组地址/值/DPT）。查询调用 HistoryService.Query。模拟量（Temperature/Light/Humidity/CO2 等 DPT 9.x）数据传入 TrendChart 渲染。导出调用 HistoryService.ExportCsv。  
4. **LogPage.xaml/cs**：顶部筛选栏（类型下拉/级别下拉/时间范围/关键词/查询/导出）。操作栏（暂停滚动/继续/清空）。主体 DataGrid 或 ListBox+ItemTemplate（时间戳/类型/级别/内容）。按级别着色：Error=#e94560, Warning=#ffaa00, Info=#888899。绑定 LogService.Logs。筛选调用 LogService.Filter。订阅 LogService.OnLogAdded 自动追加（暂停时停止追加）。导出调用 LogService.Export。 |

#### T05: 调试工具页面迁移 + 最终集成

| 项 | 内容 |
|----|------|
| **Task ID** | T05 |
| **Task Name** | 调试工具页面迁移（5 个现有面板提取为 UserControl）+ 最终集成调试 |
| **Priority** | P0 |
| **Dependencies** | T01（需要基础设施和样式提取） |
| **Source Files** | `Views/ConnectionPage.xaml` [新增], `Views/ConnectionPage.xaml.cs` [新增], `Views/MonitorPage.xaml` [新增], `Views/MonitorPage.xaml.cs` [新增], `Views/CommandsPage.xaml` [新增], `Views/CommandsPage.xaml.cs` [新增], `Views/QuickSendPage.xaml` [新增], `Views/QuickSendPage.xaml.cs` [新增], `Views/ScanPage.xaml` [新增], `Views/ScanPage.xaml.cs` [新增] |
| **描述** | 1. **ConnectionPage**：从 MainWindow.xaml 提取 panelConnection 的 XAML。代码迁移：BtnConnectTunnel/BtnConnectRoute/BtnConnectUsb/BtnDisconnect/BtnRefreshUsb 事件处理、OnConnectionStateChanged、UpdateConnectionUI。构造函数接收 KnxService + LogService。IP 设置通过属性暴露给 MainWindow 的 SaveSettings/LoadSettings。  
2. **MonitorPage**：提取 panelMonitor 的 XAML。迁移：_busLogs 集合、OnGroupMessageReceived（构建 BusLogEntry + 筛选）、BtnPauseLog/BtnClearLog/BtnExportLog。构造函数接收 KnxService + LogService。  
3. **CommandsPage**：提取 panelCommands 的 XAML。迁移：_commands 集合、InitializeDefaultCommands、BtnAddCommand/BtnDeleteCommand/BtnEnableAll/BtnDisableAll/BtnExportCommands/BtnImportCommands、BtnStartExec/BtnStopExec、OnEngineStatusChanged。构造函数接收 KnxService + ExecutionEngine + LogService。指令持久化迁移到此页面（或委托给一个简单的 CommandService）。  
4. **QuickSendPage**：提取 panelQuickSend 的 XAML。迁移：_quickHistory 集合、QuickSendHistory 类、BtnQuickSend_Click、DgQuickHistory_DoubleClick。构造函数接收 KnxService + LogService。  
5. **ScanPage**：提取 panelScan 的 XAML。迁移：_devices 集合、DeviceInfo 类、BtnScanIp/BtnScanUsb、DgDevices_DoubleClick。构造函数接收 KnxService + LogService。  
6. **最终集成**：在 MainWindow.xaml.cs 中实例化所有 10 个页面 UserControl 并缓存到 _pages 字典。验证导航切换正常、服务注入正确、样式全局可用、i18n 动态切换正常。确保现有调试功能行为不变。 |

---

### 8. 共享知识（跨文件约定）

#### 8.1 命名规范

| 类别 | 规范 | 示例 |
|------|------|------|
| 命名空间 | 保持 `KnxDebugger`（不重命名） | `KnxDebugger.Views`, `KnxDebugger.Services` |
| 文件夹 | Views/ 放页面 UserControl, Views/Controls/ 放共享控件 | `Views/ControlPage.xaml` |
| 类名 | PascalCase，页面以 `Page` 结尾，服务以 `Service` 结尾 | `ControlPage`, `DevicePointService` |
| i18n key | `模块.字段` 格式，PascalCase | `Nav.Control`, `Ctrl.AllOn`, `DP.AddPoint` |
| XAML x:Name | camelCase，前缀标明类型 | `txtIpTunnelIp`, `btnConnect`, `dgCommands`, `cmbExecMode` |
| 事件处理 | `Btn<Name>_Click`, `Nav_Click`, `On<Event>` | `BtnConnectTunnel_Click`, `OnGroupMessageReceived` |

#### 8.2 样式复用策略

- **MainStyles.xaml** 在 App.xaml 中全局合并，所有 UserControl 可直接用 `{StaticResource StyleKey}` 引用
- 新增样式也放入 MainStyles.xaml，不要在 UserControl 内部定义重复样式
- 颜色常量（已在样式中固化）：
  - 背景：`#1a1a2e`（主背景）, `#16213e`（卡片）, `#0d0d1a`（输入框/日志栏）
  - 主色：`#00ccff`（高亮文字/标题）, `#0066cc`（主按钮）
  - 状态色：`#00cc66`（成功/连接）, `#e94560`（危险/断开）, `#ffaa00`（警告）
  - 文字色：`#e0e0e0`（主文字）, `#aaaacc`（次要文字）, `#8888aa`（辅助文字）

#### 8.3 服务实例化与注入

```csharp
// MainWindow 构造函数中的服务创建顺序（有依赖关系）：
_knx = new KnxService();                                    // 1. 无依赖
_logger = new LogService();                                 // 2. 无依赖
_logger.SubscribeKnxLogs(_knx);                             //    订阅 KnxService.LogMessage
_devicePoints = new DevicePointService();                   // 3. 无依赖
_devicePoints.Load();                                       //    加载持久化数据
_history = new HistoryService();                            // 4. 无依赖
_statusManager = new StatusManager(_knx, _devicePoints, _history, _logger); // 5. 依赖 1,3,4
_statusManager.Start();                                     //    开始监听总线
_schedules = new ScheduleService(_knx, _devicePoints, _logger); // 6. 依赖 1,3,2
_schedules.Load();                                          //    加载持久化数据
_schedules.Start();                                         //    启动定时器
_engine = new ExecutionEngine(_knx);                        // 7. 依赖 1（现有）

// 页面创建（构造函数注入服务）：
_pages["control"]   = new ControlPage(_knx, _devicePoints, _logger, _statusManager);
_pages["points"]    = new DevicePointsPage(_devicePoints, _knx, _logger);
_pages["tasks"]     = new TaskPage(_schedules, _devicePoints, _logger);
_pages["history"]   = new HistoryPage(_history, _devicePoints);
_pages["logs"]      = new LogPage(_logger);
_pages["connection"]= new ConnectionPage(_knx, _logger);
_pages["monitor"]   = new MonitorPage(_knx, _logger);
_pages["commands"]  = new CommandsPage(_knx, _engine, _logger);
_pages["quicksend"] = new QuickSendPage(_knx, _logger);
_pages["scan"]      = new ScanPage(_knx, _logger);
```

#### 8.4 数据持久化路径

所有数据存储在 `%LOCALAPPDATA%/KnxDebugger/` 下：

```
%LOCALAPPDATA%/KnxDebugger/
├── settings.json              # 语言、IP 设置（现有，MainWindow 管理）
├── crash.log                  # 崩溃日志（现有，App.xaml.cs 管理）
├── config/
│   ├── device_points.json     # 设备点位列表（DevicePointService 管理）
│   ├── schedules.json         # 定时任务列表（ScheduleService 管理）
│   └── scenes.json            # 场景列表（ScheduleService 管理）
└── history/
    ├── 2026-05-26.json        # 按天历史记录（HistoryService 管理）
    ├── 2026-05-27.json
    └── ...
```

#### 8.5 JSON 序列化约定

- 使用 `Newtonsoft.Json`（`JsonConvert.SerializeObject` / `DeserializeObject`）
- `Formatting.Indented` 便于人工查看
- `CurrentValue` 和 `NextTriggerTime` 等运行时属性标注 `[JsonIgnore]`
- 枚举序列化为字符串（默认行为）或数值（保持一致即可）
- 编码统一 `Encoding.UTF8`

#### 8.6 i18n Key 命名规范

新增 key 按模块分组：

| 前缀 | 模块 | 示例 |
|------|------|------|
| `Nav.` | 导航栏 | `Nav.Control`, `Nav.Points`, `Nav.Debug` |
| `Ctrl.` | 控制页面 | `Ctrl.Title`, `Ctrl.AllAreas`, `Ctrl.NotConnected`, `Ctrl.AllOn`, `Ctrl.AllOff` |
| `DP.` | 设备点位 | `DP.Title`, `DP.AddPoint`, `DP.SearchName`, `DP.FilterArea` |
| `Task.` | 任务管理 | `Task.Title`, `Task.Schedules`, `Task.Scenes`, `Task.CallScene`, `Task.NextTrigger` |
| `Hist.` | 历史数据 | `Hist.Title`, `Hist.Query`, `Hist.StartDate`, `Hist.EndDate`, `Hist.NoData` |
| `LogMgmt.` | 日志管理 | `LogMgmt.Title`, `LogMgmt.AllTypes`, `LogMgmt.AllLevels`, `LogMgmt.SearchKeyword` |
| `DevType.` | 设备类型 | `DevType.Light`, `DevType.Dimmer`, `DevType.ColorTemp`, ... `DevType.Curtain` |

#### 8.7 线程安全约定

- KnxService 的事件回调（GroupMessageReceived, ConnectionStateChanged）在非 UI 线程触发
- 所有 UI 更新必须通过 `Dispatcher.Invoke(() => { ... })` 或 `Dispatcher.BeginInvoke`
- LogService.OnKnxLog 被 KnxService 的后台线程调用，内部需 Dispatcher 线程安全
- Loc.cs 已通过 volatile + copy-on-write 保证线程安全（现有实现，无需修改）
- DevicePoint.CurrentValue 赋值时需在 UI 线程执行（触发 PropertyChanged）

#### 8.8 DataGrid 列头刷新

WPF 的 DataGridColumn 不在视觉树中，DynamicResource 语言切换时列头不会自动刷新。需在 OnLanguageChanged 中手动刷新：

```csharp
// 每个页面的 DataGrid 需维护列头 key 数组
private static readonly string[] _colKeys = { "Col.Timestamp", "Col.Name", ... };
// 语言切换时调用
for (int i = 0; i < dg.Columns.Count && i < _colKeys.Length; i++)
    dg.Columns[i].Header = Loc.Get(_colKeys[i]);
```

MainWindow.OnLanguageChanged 中遍历所有页面调用其刷新方法，或通过接口/事件通知各页面。

---

### 9. 任务依赖图

```mermaid
graph TD
    T01["T01: 项目基础设施<br/>+ 数据模型 + 样式提取<br/>(13 files)"]
    T02["T02: 服务层实现<br/>(6 files)"]
    T03["T03: 控制页面 + 设备点位<br/>+ 设备卡片控件<br/>(6 files)"]
    T04["T04: 任务管理 + 历史数据<br/>+ 日志管理 + 趋势图<br/>(8 files)"]
    T05["T05: 调试工具页面迁移<br/>+ 最终集成<br/>(10 files)"]

    T01 --> T02
    T01 --> T03
    T02 --> T03
    T01 --> T04
    T02 --> T04
    T01 --> T05

    style T01 fill:#0066cc,color:#fff
    style T02 fill:#00aa44,color:#fff
    style T03 fill:#00ccff,color:#000
    style T04 fill:#00ccff,color:#000
    style T05 fill:#ffaa00,color:#000
```

**依赖说明**：
- **T01** 是基础任务，所有其他任务都依赖它（样式、模型、MainWindow 壳）
- **T02** 依赖 T01（需要数据模型），是 T03/T04 的前置
- **T03** 和 **T04** 依赖 T01 + T02，可**并行开发**
- **T05** 仅依赖 T01（主要是提取现有代码为 UserControl），可与 T02/T03/T04 **并行开发**
- **推荐执行顺序**：T01 → T02 → (T03 ∥ T04 ∥ T05) → 集成测试

---

### 附录：设备类型与 DPT 映射速查表

| DeviceType | 枚举值 | 控制 DPT | 控件类型 | 值范围 | 备注 |
|------------|--------|----------|----------|--------|------|
| Light | 0 | DPT 1.001 (Switch) | ToggleButton | "1"/"0" | 开关灯 |
| Dimmer | 1 | DPT 5.001 (Percent) | Slider | 0-100 (%) | 防抖 300ms |
| ColorTemp | 2 | DPT 5.001 (Percent) | Slider | 2700-6500 (K) | 值映射 0-255 |
| Rgb | 3 | DPT 232.600 (RGB) | 色块+Popup | "R,G,B" | 3 字节 |
| Hvac | 4 | DPT 20.102 (HVAC Mode) | 按钮组 | 0-5 | Auto/Comfort/Standby/Economy/BuildingProtection |
| FloorHeating | 5 | DPT 9.001 (Temperature) | Slider | 16-30 (°C) | EIS5 浮点 |
| FreshAir | 6 | DPT 5.001 (Percent) | 按钮组 | 0-100 | 1/2/3 档 + Auto |
| Music | 7 | DPT 5.001 (Percent) | Combo+Slider | 0-100 (%) | 音源+音量 |
| Sensor | 8 | — (只读) | TextBlock | — | 无控制地址 |
| Curtain | 9 | DPT 5.001 (Percent) | Slider+按钮 | 0-100 (%) | 开合百分比 |

> 所有 DPT 编解码由现有 `DptDecoder.cs` 处理，无需新增 DPT 逻辑。
