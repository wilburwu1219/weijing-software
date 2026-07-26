# 控制页面（ControlPage）UI 优化 —— 架构设计与实现任务分解

> 文档作者：架构师 高见远（software-architect）
> 项目：`knx-debugger-wpf`（命名空间 `KnxDebugger`，程序集 `WeijingControl`，.NET 8 WPF + Knx.Falcon.Sdk 6.1.6）
> 配套图文件：`docs/controlpage-class.mermaid`（类图）、`docs/controlpage-sequence.mermaid`（时序图）
> 说明：用户已提供详细 PRD，本文档**只做架构设计与任务分解，不含实现代码**。

---

## 0. 现状核实摘要（基于 Read / Grep 工具）

| 项 | 核实结论 | 来源 |
|---|---|---|
| MVVM 框架 | **`CommunityToolkit.Mvvm` 8.3.2 已在 csproj 引用**，`ViewModels/EnergyViewModel.cs` 已用 `[ObservableProperty]`/`[RelayCommand]` | `WeijingControl.Wpf.csproj` L22、`ViewModels/EnergyViewModel.cs` |
| 现有控制页 | `Views/ControlPage.xaml(.cs)` 为**纯 code-behind**（非 MVVM）；左侧 TreeView 由 `DevicePoint.Area/Room` 字符串动态构建，右侧为 `DeviceCard` 卡片网格；深色硬编码（#1a1a2e/#12122a） | `Views/ControlPage.xaml` L5、L13 |
| 空间层级 | **已有完整实现**：`Models/Area.cs`、`Floor.cs`、`Room.cs` + `Services/SpaceService.cs`（含三级 CRUD、`SpacesChanged` 事件、单例 `App.Spaces`） | `Services/SpaceService.cs`、`App.xaml.cs` L24/L67 |
| 主题系统 | `ThemeService` 运行时切换 `Theme.Light.xaml`/`Theme.Dark.xaml`；但 `Resources/MainStyles.xaml` **大量硬编码深色 hex（#0d0d1a/#1a1a3e/#00ccff…）且未用 `DynamicResource` 引用语义画刷** | `Resources/MainStyles.xaml`、`App.xaml` L9-10 |
| “设置文字看不到”根因 | `MainStyles.xaml` 所有控件样式写死深色；`Theme.Light.xaml` 仅定义少量语义键（`Brand.Bg`/`Brand.TextPrimary`…）而控件从不引用；且 `MainWindow.xaml`、`SpaceEditDialog.xaml` 直接 `Background="#1a1a2e"`。浅色主题下只有 `Brand.*` 键变化，控件/窗口仍深色 → 对比度错乱 | 上述文件 |
| 权限 | `Models/UserInfo.cs` 已有 `UserType` 枚举（`Normal`/`Admin`）；登录态在 `App.Auth.CurrentUser` | `Models/UserInfo.cs` L10/L25 |
| 设备控件 | 现有 `Views/Controls/DeviceCard.xaml` 为固定 200×170 深色卡片，可作新版 `DeviceWidget` 参考，但需 MVVM 化 | `Views/Controls/DeviceCard.xaml` |
| 资源字典嵌入 | `App.xaml` 合并顺序：`MainStyles.xaml` → `Theme.Light.xaml`（MainStyles 在前，其硬编码值不被后续主题覆盖） | `App.xaml` L7-12 |

**结论**：基于现有框架，**复用** `SpaceService`（建筑=Area / 楼层=Floor / 房间·功能页=Room）、`ThemeService`、`DevicePoint`、`IRefreshable`，**新增**组态页/控件模型 + `ControlPageService` + 权限服务 + 一套 MVVM ViewModel，并将主题改为语义化 `DynamicResource` 驱动以根治色值 bug。

---

## 1. 实现方案 + 框架选型

### 1.1 MVVM 框架：**CommunityToolkit.Mvvm（已引用 8.3.2）**
- **推荐理由**：轻量、源生成器（`[ObservableProperty]`/`[RelayCommand]`）零样板；与现有“手写构造注入”风格一致（无 DI 容器，服务在 `MainWindow()` 中 `new` 后传入页面构造函数）；.NET 8 原生兼容；`EnergyViewModel` 已验证可用。
- **不推荐 Prism**：过重（Region/事件聚合器），现项目未用，引入成本高、与现有扁平页面切换（`ContentControl` + 字典）冲突。
- **不使用纯手写 `INotifyPropertyChanged`**：样板多、易错，已有 CTK 不必重复造轮子。

### 1.2 控件库选型：**优先原生 WPF；若引入第三方，选 HandyControl（不推荐 Material Design In Xaml）**
| 候选 | 推荐度 | 理由 |
|---|---|---|
| **原生 WPF + 自定义语义主题字典** | ★★★ 首选 | 完全契合“WPF 原生控件优先”；主题色值 bug 根治最容易；无第三方依赖与版本/主题冲突风险 |
| **HandyControl**（3.5.x） | ★★ 可选 | 扁平、商务/工控风格，契合“扁平化/减少渐变阴影/智能建筑软件”；内置 TreeView 右键菜单、Window/Dialog 可省力。**但**其自带主题字典须与 `ThemeService` 协调（覆盖其 Primary 画刷或仅取个别控件），否则会和我们语义主题打架 |
| **Material Design In Xaml** | ☆ 不推荐 | 偏 Material 消费级视觉，阴影/渐变多，与“扁平化/工控简约”需求冲突；主题体系独立，难与现有 `Brand.*` 键融合 |

> **决策点**：是否引入第三方库本身列为【待明确事项 #1】。本设计默认“原生 WPF 优先”，仅把 HandyControl 作为可选增强（用于 TreeView 右键菜单 / 弹窗外壳）。无论是否引入，所有颜色均走本项目语义主题键。

### 1.3 主题与“文字看不到”修复方案（关键）
1. **新建 `Resources/Theme.Semantic.xaml`**：集中定义一组语义画刷键（见 §7 共享知识）。
2. **重写 `Theme.Light.xaml` / `Theme.Dark.xaml`**：二者均引用并**覆盖同一组语义键**；深色只改中性色（Bg/Surface/Text*/Border/Control*/Input*），品牌色（Primary/Secondary/Accent）不变——与现有 `ThemeService.SwitchMode` 设计一致。
3. **重写 `Resources/MainStyles.xaml`**：所有控件样式（NavButton/PrimaryButton/InputBox/InputCombo/CardBorder/DataGrid*/StatusDot…）改用 `{DynamicResource 语义键}`，**杜绝硬编码 hex**。
4. **全量整改**：`MainWindow.xaml`、`Views/Settings/SpaceEditDialog.xaml`、`ControlPage.xaml` 等所有写死 `Background="#1a1a2e"` 之处改为 `DynamicResource`。
5. **硬性规则**：XAML 中**禁止硬编码颜色**，一律 `DynamicResource` 引用语义键；`Foreground` 默认继承，不在叶子控件写死。

---

## 2. 文件列表（新建 / 修改，相对路径）

### 新建文件
| 路径 | 类型 | 说明 |
|---|---|---|
| `Resources/Theme.Semantic.xaml` | 资源字典 | 语义画刷键定义（浅/深共用键名） |
| `Models/ControlPageConfig.cs` | 模型 | 组态页（一个 Room 对应一页） |
| `Models/WidgetConfig.cs` | 模型 | 画布上的设备控件配置（含 `WidgetKind` 枚举） |
| `Services/ControlPageService.cs` | 服务 | 组态页 CRUD + `controlpages.json` 持久化 |
| `Services/PermissionService.cs` | 服务 | 包装 `AuthService`，暴露 `Mode`/`IsAdministator`/`CanDesign` |
| `ViewModels/SpaceNodeViewModel.cs` | VM | 树节点（包装 Area/Floor/Room + CRUD 命令） |
| `ViewModels/ControlPageViewModel.cs` | VM | 控制页根 VM（树 / 画布 / 页面管理 / 模式） |
| `ViewModels/CanvasViewModel.cs` | VM | 画布缩放/平移/控件集合 |
| `ViewModels/WidgetViewModel.cs` | VM | 单个设备控件 VM |
| `ViewModels/PageManageViewModel.cs` | VM | 页面管理弹窗 VM |
| `Views/Controls/DeviceWidget.xaml(.cs)` | 控件 | MVVM 化的设备控件（替代 DeviceCard 渲染） |
| `Views/Controls/PageManagePanel.xaml(.cs)` | 控件 | 右上角折叠式页面管理弹窗内容 |

### 修改文件
| 路径 | 修改点 |
|---|---|
| `App.xaml` | 合并 `Theme.Semantic.xaml`（置于最前）+ 调整字典顺序 |
| `Resources/Theme.Light.xaml` | 引用语义键、补齐中性色 |
| `Resources/Theme.Dark.xaml` | 同上（深色中性值） |
| `Resources/MainStyles.xaml` | 全部改为 `DynamicResource` 语义键 |
| `Views/ControlPage.xaml` | 重写为左右分栏 + TreeView + 画布 + 悬浮工具栏 + 页面管理图标 |
| `Views/ControlPage.xaml.cs` | 改为 VM 绑定 + 构造注入（`ControlPageViewModel`） |
| `App.xaml.cs` | 初始化 `ControlPageService`、`PermissionService` 为全局单例 |
| `Views/Settings/SpaceEditDialog.xaml(.cs)` | 背景/前景改 `DynamicResource`；被页面管理复用 |
| `MainWindow.xaml(.cs)` | 导航“控制”项保持不变；背景改 `DynamicResource`（顺带修复） |

---

## 3. 数据结构和接口（类图）

> 完整 Mermaid 见 `docs/controlpage-class.mermaid`。

```mermaid
classDiagram
    class Area {
        +string Id
        +string Name
        +string Code
        +string Description
        +int OrderIndex
    }
    class Floor {
        +string Id
        +string AreaId
        +string Name
        +int LevelIndex
        +int OrderIndex
    }
    class Room {
        +string Id
        +string AreaId
        +string FloorId
        +string Name
        +string Code
        +double AreaM2
        +int OrderIndex
    }
    class DevicePoint {
        +string Id
        +string Name
        +DeviceType DeviceType
        +string ControlAddress
        +string StatusAddress
        +string Area
        +string Room
        +string FloorId
        +bool Enabled
        +string CurrentValue
    }
    class ControlPageConfig {
        +string Id
        +string SpaceId
        +string Name
        +string BackgroundImage
        +double CanvasWidth
        +double CanvasHeight
        +List~WidgetConfig~ Widgets
    }
    class WidgetConfig {
        +string Id
        +string DevicePointId
        +WidgetKind Kind
        +double X
        +double Y
        +double Width
        +double Height
        +double Rotation
        +int ZIndex
        +string Label
        +bool Locked
    }
    class WidgetKind {
        <<enum>>
        Light
        Dimmer
        ColorTemp
        Rgb
        Rgbcw
        Hvac
        Curtain
        Sensor
        Scene
        Presence
        AirQuality
        Meter
    }
    class ObservableObject {
        <<base CTK>>
    }
    class SpaceNodeViewModel {
        +string Id
        +string Name
        +SpaceNodeType NodeType
        +ObservableCollection~SpaceNodeViewModel~ Children
        +bool IsSelected
        +bool IsExpanded
        +ICommand AddCommand
        +ICommand EditCommand
        +ICommand CopyCommand
        +ICommand DeleteCommand
    }
    class ControlPageViewModel {
        +ObservableCollection~SpaceNodeViewModel~ TreeNodes
        +SpaceNodeViewModel SelectedNode
        +CanvasViewModel Canvas
        +PageManageViewModel PageManage
        +bool IsDesignMode
        +bool IsConnected
        +ICommand LoadSelectedPageCommand
        +ICommand ToggleModeCommand
        +ICommand OpenPageManageCommand
        +void OnSpacesChanged()
    }
    class CanvasViewModel {
        +double Scale
        +double OffsetX
        +double OffsetY
        +double CanvasWidth
        +double CanvasHeight
        +string BackgroundImage
        +ObservableCollection~WidgetViewModel~ Widgets
        +ICommand ZoomInCommand
        +ICommand ZoomOutCommand
        +ICommand ResetViewCommand
        +ICommand FullscreenCommand
        +void Pan(dx, dy)
        +void ZoomTo(pt, factor)
        +void LoadConfig(ControlPageConfig cfg)
    }
    class WidgetViewModel {
        +string Id
        +WidgetKind Kind
        +double X
        +double Y
        +double Width
        +double Height
        +bool IsSelected
        +string Label
        +string CurrentState
        +ICommand ControlCommand
        +ICommand SelectCommand
    }
    class PageManageViewModel {
        +ObservableCollection~Area~ Areas
        +ObservableCollection~Floor~ Floors
        +ObservableCollection~Room~ Rooms
        +ICommand AddBuildingCommand
        +ICommand EditBuildingCommand
        +ICommand DeleteBuildingCommand
        +ICommand CopyBuildingCommand
        +ICommand AddFloorCommand
        +ICommand AddRoomCommand
        +void RefreshFromSpaceService()
    }
    class PermissionService {
        +bool IsAdministator
        +EditMode Mode
        +bool CanDesign
        +bool CanControl
        +event Action ModeChanged
        +void SetMode(EditMode m)
    }
    class EditMode {
        <<enum>>
        Design
        Operate
    }
    class SpaceService {
        +IEnumerable~Area~ GetAreas()
        +IEnumerable~Floor~ GetFloors(areaId)
        +IEnumerable~Room~ GetRooms(floorId, areaId)
        +void AddArea(a)
        +void AddFloor(f)
        +void AddRoom(r)
        +void DeleteArea(id)
        +void DeleteFloor(id)
        +void DeleteRoom(id)
        +event Action SpacesChanged
    }
    class ControlPageService {
        +IEnumerable~ControlPageConfig~ GetAll()
        +ControlPageConfig GetBySpaceId(id)
        +void Save(ControlPageConfig cfg)
        +void Delete(id)
        +event Action ConfigsChanged
    }
    class ThemeService {
        +void SwitchMode(mode)
        +event Action ThemeChanged
    }
    class AuthService {
        +UserInfo CurrentUser
    }

    Area "1" *-- "0..*" Floor : contains
    Floor "1" *-- "0..*" Room : contains
    ControlPageConfig "1" *-- "0..*" WidgetConfig : has
    Room "1" ..> "0..1" ControlPageConfig : configured by
    DevicePoint "1" ..> "0..*" WidgetConfig : referenced by

    ObservableObject <|-- SpaceNodeViewModel
    ObservableObject <|-- ControlPageViewModel
    ObservableObject <|-- CanvasViewModel
    ObservableObject <|-- WidgetViewModel
    ObservableObject <|-- PageManageViewModel

    SpaceNodeViewModel "1" *-- "0..*" SpaceNodeViewModel : children
    ControlPageViewModel o-- CanvasViewModel : owns
    ControlPageViewModel o-- PageManageViewModel : owns
    ControlPageViewModel ..> SpaceService : reads
    ControlPageViewModel ..> ControlPageService : reads
    ControlPageViewModel ..> PermissionService : queries
    CanvasViewModel "1" *-- "0..*" WidgetViewModel : holds
    PageManageViewModel ..> SpaceService : CRUD
    PermissionService ..> AuthService : wraps
```

**关系要点**
- 空间层级：`Area 1—* Floor 1—* Room`（树的三级 = 建筑→楼层→房间/功能页）。
- 一个 `Room` 对应一个 `ControlPageConfig`（组态页）；`ControlPageConfig` 聚合 `WidgetConfig` 列表。
- `WidgetConfig.DevicePointId` 关联 `DevicePoint.Id`；`WidgetKind` 对齐 `DeviceType` 并补充 `Scene`（场景按钮，引用 `Models/Scene.cs`）。
- `ControlPageViewModel` 聚合 `CanvasViewModel` 与 `PageManageViewModel`，向 `SpaceService`/`ControlPageService`/`PermissionService` 取数。

---

## 4. 程序调用流程（时序图）

> 完整 Mermaid 见 `docs/controlpage-sequence.mermaid`（含 4 个流程）。

### ① 树节点选中 → 加载组态页
```mermaid
sequenceDiagram
    actor User
    participant TV as TreeView(XAML)
    participant SN as SpaceNodeViewModel
    participant CP as ControlPageViewModel
    participant Svc as ControlPageService
    participant CV as CanvasViewModel
    participant DC as DeviceWidget(Items)

    User->>TV: 点击“一层照明”节点
    TV->>SN: SelectedItemChanged → IsSelected
    SN->>CP: SelectedNode 变更(INPC)
    CP->>CP: LoadSelectedPageCommand.Execute
    CP->>Svc: GetBySpaceId(Room.Id)
    alt 存在组态
        Svc-->>CP: ControlPageConfig
        CP->>CV: LoadConfig(config)
        CV->>CV: 重建 Widgets(WidgetViewModel)
        CV->>DC: ItemsSource 刷新
        DC-->>User: 画布渲染设备控件
    else 无组态(首次)
        Svc-->>CP: null
        CP->>CV: LoadDefaultForRoom(room)
        CV-->>User: 空白画布 + “点击添加设备”提示
    end
```

### ② 画布滚轮缩放 / 拖拽平移
```mermaid
sequenceDiagram
    actor User
    participant Canvas as Canvas(View)
    participant CV as CanvasViewModel
    participant XF as ScaleTransform
    participant TT as TranslateTransform

    User->>Canvas: 鼠标滚轮(Delta)
    Canvas->>CV: ZoomTo(centerPoint, factor)
    CV->>CV: Scale = Clamp(Scale*factor, 0.2, 4)
    CV->>XF: ScaleX/ScaleY = Scale(INPC)
    XF-->>Canvas: 视觉缩放
    User->>Canvas: 左键拖拽(MouseDown+Move)
    Canvas->>CV: Pan(dx, dy)
    CV->>TT: OffsetX/OffsetY += delta(INPC)
    TT-->>Canvas: 视觉平移
    User->>Canvas: 点击工具栏“重置”
    Canvas->>CV: ResetViewCommand
    CV->>XF: Scale = 1
    CV->>TT: OffsetX = OffsetY = 0
```

### ③ 页面管理弹窗增删改（建筑/楼层/房间）
```mermaid
sequenceDiagram
    actor Admin
    participant Icon as 页面管理图标
    participant PM as PageManagePanel(Popup)
    participant PMV as PageManageViewModel
    participant SS as SpaceService
    participant CP as ControlPageViewModel
    participant Dlg as SpaceEditDialog(复用)

    Admin->>Icon: 点击右上角图标
    Icon->>PM: IsOpen = true(展开折叠面板)
    Admin->>PMV: AddBuildingCommand
    PMV->>Dlg: 打开 SpaceEditDialog(类型=Area)
    Admin->>Dlg: 填 名称/排序/上级
    Dlg->>PMV: 确认
    PMV->>SS: AddArea(area)
    SS->>SS: Save() + 触发 SpacesChanged
    SS->>CP: SpacesChanged 事件
    CP->>CP: OnSpacesChanged → 重建 TreeNodes
    CP-->>Admin: 左侧树新增“建筑”节点
    Note over PMV,SS: 楼层/房间同理(AddFloor/AddRoom，含归属上级下拉)
```

### ④ 权限模式切换（管理员设计模式 / 操作员控制模式）
```mermaid
sequenceDiagram
    actor User
    participant Auth as AuthService/UserInfo
    participant PS as PermissionService
    participant CP as ControlPageViewModel
    participant UI as ControlPage(XAML)

    User->>Auth: 登录(admin / 普通用户)
    Auth->>PS: 构造(CurrentUser)
    PS->>PS: IsAdministator = (UserType==Admin)
    PS->>PS: Mode = IsAdministator ? Design : Operate
    PS->>CP: 通知 ModeChanged
    CP->>CP: IsDesignMode = (Mode==Design)
    CP->>UI: IsDesignMode(INPC)
    alt 管理员
        UI-->>User: 显示编辑按钮/右键菜单/拖拽手柄(设计模式)
        User->>CP: ToggleModeCommand
        CP->>PS: SetMode(Operate)
        UI-->>User: 切换为操作员视图(隐藏编辑)
    else 普通操作员
        UI-->>User: 仅控制与预览，编辑入口禁用/隐藏
        Note over UI: ToggleMode 按钮 IsEnabled=false
    end
```

---

## 5. 任务列表（有序、含依赖、按实现顺序，≤5 个）

> 规则遵循：T01 为基础设施；每任务 ≥3 文件；依赖尽量收敛于 T01/T02。

| ID | 任务名 | 源文件（新建/修改） | 依赖 | 优先级 | 验收点 |
|---|---|---|---|---|---|
| **T01** | 项目基础设施与主题修复（语义主题 + 权限服务骨架） | `Resources/Theme.Semantic.xaml`(新)、`Resources/Theme.Light.xaml`(改)、`Resources/Theme.Dark.xaml`(改)、`Resources/MainStyles.xaml`(改)、`App.xaml`(改)、`Services/PermissionService.cs`(新) | 无 | P0 | 切浅/深主题后 MainWindow/Settings/ControlPage 文字与背景对比度正常（根治“设置文字看不到”）；XAML 全走 `DynamicResource`；`PermissionService` 能从 `App.Auth.CurrentUser` 暴露 `IsAdministator`/`Mode` |
| **T02** | 空间层级与组态数据模型 + 配置服务 | `Models/ControlPageConfig.cs`(新)、`Models/WidgetConfig.cs`(新)、`Services/ControlPageService.cs`(新)、`App.xaml.cs`(改，初始化服务) | 无（与 T01 并行，仅共享命名/资源约定） | P0 | `ControlPageService` 可加载/保存 `controlpages.json`；`GetBySpaceId(Room.Id)` 正确返回；与现有 `SpaceService` 并存不冲突 |
| **T03** | 控制页 MVVM 外壳 + 树形导航（选中加载） | `ViewModels/SpaceNodeViewModel.cs`(新)、`ViewModels/ControlPageViewModel.cs`(新)、`Views/ControlPage.xaml`(重写)、`Views/ControlPage.xaml.cs`(改) | T01, T02 | P0 | 左右分栏；左侧 TreeView 由 `SpaceService` 构建 建筑→楼层→房间；点击节点右侧画布加载对应 `ControlPageConfig`；复用 `IRefreshable` 做语言刷新 |
| **T04** | 组态画布（缩放/平移）+ 设备控件 Widget | `ViewModels/CanvasViewModel.cs`(新)、`ViewModels/WidgetViewModel.cs`(新)、`Views/Controls/DeviceWidget.xaml(.cs)`(新)、`Views/ControlPage.xaml`(改：画布区 + 悬浮工具栏容器) | T03 | P1 | 滚轮以光标为中心缩放(0.2–4.0)；左键拖拽平移；工具栏 放大/缩小/重置/全屏 可用；设备控件按 `DevicePoint` 状态实时刷新 |
| **T05** | 页面管理弹窗 + 权限模式切换 + 集成联调 | `ViewModels/PageManageViewModel.cs`(新)、`Views/Controls/PageManagePanel.xaml(.cs)`(新)、`Services/PermissionService.cs`(完善)、`Views/ControlPage.xaml`(改：右上角图标 + 弹窗 + 模式切换入口) | T03, T01 | P1 | 右上角图标展开折叠式页面管理面板，可对建筑/楼层/房间增删改（名称/排序/上级）；管理员可见编辑、可切换设计/操作模式；操作员隐藏编辑、锁定设计模式 |

**依赖关系图**

```mermaid
graph TD
    T01[T01 基础设施/主题修复]
    T02[T02 数据模型/配置服务]
    T03[T03 控制页外壳+树]
    T04[T04 画布+设备控件]
    T05[T05 页面管理+权限]
    T01 --> T03
    T02 --> T03
    T03 --> T04
    T03 --> T05
    T01 --> T05
```

---

## 6. 依赖包列表

| 包 | 版本 | 状态 | 用途 |
|---|---|---|---|
| `CommunityToolkit.Mvvm` | 8.3.2 | **已引用** | MVVM（ObservableObject / [ObservableProperty] / [RelayCommand]） |
| `Microsoft.Xaml.Behaviors.Wpf` | 1.1.135 | **建议新增** | 画布 `MouseWheel`/`Drag` 行为，MVVM 友好地处理缩放/平移，避免 code-behind |
| `HandyControl` | 3.5.3 | 可选（见待明确 #1） | 若引入第三方，取 TreeView 右键菜单 / 弹窗外壳；须确认 net8 兼容 |
| `MaterialDesignThemes` / `MaterialDesignColors` | 4.9.x | 不推荐 | 仅作对比，不建议引入 |
| `Knx.Falcon.Sdk` | 6.1.6264 | 已引用 | KNX 总线通信 |
| `Newtonsoft.Json` | 13.0.3 | 已引用 | JSON 持久化 |
| `H.NotifyIcon.Wpf` | 2.2.0 | 已引用 | 托盘 |
| `Microsoft.Web.WebView2` | 1.0.2903.40 | 已引用 | 内嵌网页（Fuxa 等） |

> 所有包均须 `.NET 8 (net8.0-windows)` 兼容。`HandyControl 3.5.x` 需实测确认；若不兼容则退回 3.4.x 或放弃引入（采用原生方案）。

---

## 7. 共享知识（跨文件约定）

- **命名规范**：ViewModel 以 `ViewModel` 结尾，放 `ViewModels/`；新模型放 `Models/`；服务放 `Services/`；控件放 `Views/Controls/`；弹窗/面板放 `Views/Controls/`。命令以 `XxxCommand` 命名，树节点命令 `Add/Edit/Copy/Delete`。
- **主题色键名（语义化，浅/深共用键名）**：
  - 品牌：`Brand.Primary` / `Brand.PrimaryLight` / `Brand.PrimaryDark` / `Brand.Secondary` / `Brand.Accent`
  - 中性（深浅不同值）：`Brand.Bg` / `Brand.BgAlt` / `Brand.Surface` / `Brand.TextPrimary` / `Brand.TextSecondary` / `Brand.Border`
  - 控件：`Brand.ControlBg` / `Brand.ControlFg` / `Brand.InputBg` / `Brand.InputFg`
  - 状态：`Brand.Danger` / `Brand.Success` / `Brand.Warning`
  - 应用文案：`App.Title` / `App.Subtitle`；`Brand.LogoPath`（BitmapImage）
  - **规则**：所有 XAML 一律 `{DynamicResource 键}`；浅/深主题只改中性键，品牌色不变（与 `ThemeService` 一致）。
- **权限模式约定**：`PermissionService.Mode ∈ {Design, Operate}`；`IsDesignMode = (Mode==Design)`。管理员默认 `Design` 且可切 `Operate`；操作员（`UserType==Normal`）强制 `Operate` 且 `ToggleMode` 禁用。UI 用 `Visibility`/`IsEnabled` 绑定 `IsDesignMode`。
- **缩放 / 平移约定**：`Scale` 默认 1.0，范围 `[0.2, 4.0]`；`OffsetX/OffsetY` 为画布坐标偏移（设备无关像素）；`RenderTransform = TransformGroup(ScaleTransform, TranslateTransform)`（先缩放后平移）；缩放以光标为锚点（数学上先补偿 Offset 再缩放）；设计模式下可拖入/拖动 Widget，操作模式禁用手柄。
- **数据绑定约定**：所有 VM 继承 `ObservableObject`；集合用 `ObservableCollection<T>`；命令用 `[RelayCommand]`；树用 `HierarchicalDataTemplate` 绑定 `SpaceNodeViewModel`；设备控件用 `ItemsControl` + `ItemTemplate` 绑定 `CanvasViewModel.Widgets`。
- **DevicePoint 关联**：`WidgetConfig.DevicePointId → DevicePoint.Id`；`DevicePoint.Area/Room/FloorId` 用于初始过滤与默认画布归属。
- **持久化**：组态数据走 `controlpages.json`（沿用 `ConfigPaths` 模式），本期仅本地 JSON，不与后端 API 同步（见待明确 #4）。

---

## 8. 待明确事项（需用户拍板）

1. **是否引入第三方控件库（HandyControl）？** 默认建议“原生 WPF 优先，不引入”；若引入须确认 net8 兼容版本与主题融合方案。
2. **空间层级模型**：复用现有 `Area/Floor/Room`（建筑=Area / 楼层=Floor / 房间·功能页=Room），还是按 PRD 字面新建 `Building/Floor/Room`？**建议复用**，避免双数据源。
3. **“功能页面 / 场景按钮”形态**：PRD 示例“平板→灯光/空调/窗帘/场景”暗示 Room 下可有子页或场景按钮。**建议 Room = 一个组态页，场景按钮作为 `WidgetKind.Scene` 的 Widget**（引用 `Models/Scene.cs`）。
4. **组态数据是否需与后端 API 同步**：本期仅本地 `controlpages.json`？还是需对接 `WeijingControl.Api`？建议本期本地优先。
5. **角色来源**：当前 `UserType` 仅 `Normal/Admin`，是否新增显式“操作员”角色，还是 `Normal` 即操作员？**建议 `Normal=操作员`、`Admin=管理员`**。
6. **DeviceCard 去留**：新版 `DeviceWidget` 完全替换旧 `DeviceCard`，还是旧页暂保留 `DeviceCard`？**建议新建 `DeviceWidget`（MVVM 化），`DeviceCard` 暂保留旧页**。

---

## 9. 针对用户 5 项要求的专门回答

### 9.1 控制页面完整布局文字示意图

```
┌───────────────────────────────────────────────────────────────────────────┐
│ 顶部状态栏（MainWindow，全局）：Logo | 连接状态 | 收发计数 | 用户 | 退出 │
├──────────────┬──────────────────────────────────────────────────────────┤
│ 左侧导航     │  控制页面（ControlPage）                                  │
│ （MainWindow  │  ┌────────────────────────────────────────────────────┐  │
│  主导航）    │  │ 标题：<当前建筑/楼层/房间>      [⚙ 页面管理图标]   │  │
│ ┌──────────┐ │  ├────────────────────────────────────────────────────┤  │
│ │ 控制(选中)│ │  │ 左侧 TreeView（240px 固定） │ 右侧 组态画布区    │  │
│ │ 任务管理  │ │  │   ▸ 总部大楼              │  ┌─────────────────┐ │  │
│ │ 报表分析  │ │  │     ├ 一层总控           │  │ 平面图背景       │ │  │
│ │ 记录      │ │  │     └ 一层照明           │  │ [灯][空调][窗帘] │ │  │
│ │ 数据管理  │ │  │   ▸ 平板                │  │ [传感器][场景]   │ │  │
│ │ 设置      │ │  │     ├ 灯光              │  │                   │ │  │
│ └──────────┘ │  │     ├ 空调              │  │ 悬浮工具栏：      │ │  │
│              │ │  │     ├ 窗帘              │  │  ＋ － ⤢ 🗖     │ │  │
│              │ │  │     └ 场景              │  └─────────────────┘ │  │
│              │ │  ├────────────────────────────────────────────────────┤  │
│              │ │  │ 底部状态条：选中设备信息 / 实时值                  │  │
│              │ │  └────────────────────────────────────────────────────┘  │
│              │  （右上角图标点击 → 折叠式“页面管理”弹窗：建筑/楼层/房间 增删改）│
└──────────────┴──────────────────────────────────────────────────────────┘
```

### 9.2 WPF 页面分层结构（XAML 根布局思路）

```
<UserControl>  Background={DynamicResource Brand.Bg}
 └─<Grid>  两列：左 240(固定) / 右 *(自适应，大屏缩放)
    ├─ 左 <Border><TreeView ItemsSource={Binding TreeNodes}
    │            ItemTemplate=HierarchicalDataTemplate(SpaceNodeViewModel)/></Border>
    └─ 右 <Grid>  三行：顶栏 / 画布 / 状态条
       ├─ 顶栏 <Grid>：标题 + [⚙页面管理图标](Visibility 受权限)
       ├─ 画布 <Border ClipToBounds>
       │    └─<Canvas RenderTransform=TransformGroup(Scale,Translate)>
       │         └─<ItemsControl ItemsSource={Binding Canvas.Widgets}
       │              ItemTemplate=DeviceWidget/>
       │    └─<StackPanel 悬浮工具栏>(放大/缩小/重置/全屏，受 IsDesignMode)
       └─ 状态条 <Border>：选中设备信息
       └─<Popup> PageManagePanel(右上角折叠弹窗)
```

### 9.3 MVVM 绑定设计思路

- **根 VM**：`ControlPageViewModel`（CTK `ObservableObject`）。`TreeNodes`（`ObservableCollection<SpaceNodeViewModel>`）由 `SpaceService` 构建；`SelectedNode` 变更触发 `LoadSelectedPageCommand` → 调用 `ControlPageService.GetBySpaceId` → 填入 `Canvas`。
- **画布 VM**：`CanvasViewModel` 暴露 `Scale/OffsetX/OffsetY/Widgets`，通过 `INPC` 驱动 `RenderTransform` 与 `ItemsControl.ItemsSource`。缩放/平移由 `Microsoft.Xaml.Behaviors.Wpf` 的 `MouseWheel`/`Drag` 行为调用 `ZoomTo`/`Pan`。
- **设备控件 VM**：`WidgetViewModel` 包装 `WidgetConfig` + 关联 `DevicePoint`，`CurrentState` 随 KNX 报文 `INPC` 刷新；`ControlCommand` 写组地址。
- **页面管理 VM**：`PageManageViewModel` 直接调用 `SpaceService` CRUD；完成后 `SpacesChanged` 事件 → `ControlPageViewModel.OnSpacesChanged` 重建树。
- **权限**：`IsDesignMode`（`PermissionService.Mode==Design`）绑定到编辑按钮/右键菜单/拖拽手柄的 `Visibility`/`IsEnabled`。

### 9.4 关键交互事件说明

| 交互 | 触发 | 处理逻辑 |
|---|---|---|
| 树节点选中 | `TreeView.SelectedItemChanged` | `SelectedNode` 变更 → `LoadSelectedPageCommand` 加载对应 `ControlPageConfig` 到画布 |
| 画布滚轮缩放 | `MouseWheel`（Behavior） | `CanvasViewModel.ZoomTo(光标点, factor)`，`Scale` 限幅 [0.2,4.0] |
| 画布拖拽平移 | `MouseLeftButtonDown/Move`（Behavior） | `CanvasViewModel.Pan(dx,dy)` 累加 `OffsetX/OffsetY` |
| 工具栏 放大/缩小/重置/全屏 | `Button.Click` → `RelayCommand` | 调用 `ZoomIn/ZoomOut/ResetView/Fullscreen` |
| 页面管理弹窗 | 右上角图标 `Click` | `PageManagePanel.IsOpen=true`；表单提交 → `SpaceService` CRUD → 树刷新 |
| 树节点右键（增/改/复制/删） | `ContextMenu` → `RelayCommand` | 仅 `IsDesignMode` 可见；调用 `SpaceNodeViewModel` 对应命令 |
| 权限模式切换 | 管理员 `ToggleMode` | `PermissionService.SetMode` → `ModeChanged` → `IsDesignMode` 变更 → UI 显隐 |
| 设备实时状态 | `KnxService.GroupMessageReceived` | 匹配 `StatusAddress` → `WidgetViewModel.CurrentState` 更新 |

### 9.5 推荐控件库选型

- **首选：原生 WPF + 自定义语义主题字典**（契合“WPF 原生控件优先”，最易根治色值 bug，零第三方风险）。
- **若引入第三方：HandyControl（3.5.x）**——扁平、商务/工控风格，契合需求；用作 TreeView 右键菜单、弹窗外壳等可选增强。
- **不推荐 Material Design In Xaml**——阴影/渐变多，与“扁平化/工控简约”冲突，且主题体系独立难融合。
- 是否引入第三方本身见【待明确事项 #1】。

---

> 交付物：`docs/system_design.md`（本文）、`docs/controlpage-class.mermaid`、`docs/controlpage-sequence.mermaid`。所有结论基于现有代码核实，可直接作为工程师实现与 QA 测试依据。
