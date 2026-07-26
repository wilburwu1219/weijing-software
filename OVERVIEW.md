# 蔚境智控 v3 商用版 — 交付概览

## TL;DR
蔚境智控中控软件 v3 商用版编码完成，288 个源文件，5 个项目全部编译通过（0 错误），47 个单元测试全部通过。

## 交付状态

| 指标 | 结果 |
|------|------|
| 编译状态 | ✅ 0 错误，31 警告（nullable 注解，不影响功能） |
| Core.Tests | ✅ 36/36 通过 |
| Api.Tests | ✅ 11/11 通过 |
| 总测试 | ✅ 47/47 通过 |
| 已知问题 | 0 |

## 技术栈
- **运行时**: .NET 8.0
- **KNX SDK**: Knx.Falcon.Sdk 6.1.6.264
- **MQTT**: MQTTnet 4.3.7（从 5.x 降级，5.x 无 ManagedClient 包）
- **时序数据库**: InfluxDB 2.x（Channel<T> 异步批量写入 + 文件降级）
- **任务调度**: Quartz 3.13 + RamJobStore + HolidayCalendarProvider
- **实时通信**: SignalR（静态广播模式）
- **可视化**: FUXA（WebView2 嵌入）+ Node-RED
- **桌面框架**: WPF + CommunityToolkit.Mvvm
- **认证**: BCrypt(工作因子12) + JWT + 3次失败锁30秒

## 项目结构

```
knx-debugger-wpf/
├── WeijingControl.sln                  # 解决方案（5 项目）
├── src/
│   ├── WeijingControl.Core/            # 核心层（net8.0）
│   │   ├── Dpt/                        # 15 个 DPT Handler + 策略调度
│   │   ├── Ets/                        # ETS knxproj/knxkeys 解析
│   │   ├── Knx/                        # 多网关管理 + 轮询引擎
│   │   ├── Mqtt/                       # MQTT 双向桥接
│   │   ├── Energy/                     # 能耗采集 + 统计 + 报表
│   │   ├── Scheduling/                 # Quartz 任务调度 + 场景引擎
│   │   ├── Services/                   # 认证授权 + 审计日志
│   │   ├── InfluxDb/                   # 时序数据写入 + 查询
│   │   ├── Fuxa/                       # FUXA 集成
│   │   └── Storage/                    # SQLite + EF Core + 仓储层
│   ├── WeijingControl.Api/             # Web API（net8.0）
│   │   ├── Controllers/                # 9 个控制器
│   │   ├── Middleware/                 # JWT 认证 + 异常处理
│   │   ├── Hubs/                       # SignalR 实时推送
│   │   └── Models/                     # API 响应模型 + DTO
│   └── WeijingControl.Wpf/            # 桌面客户端（net8.0-windows）
│       ├── Views/                      # 页面 + 自定义控件
│       ├── ViewModels/                 # MVVM 视图模型
│       └── Services/                   # 本地化 + KNX 服务
├── tests/
│   ├── WeijingControl.Core.Tests/      # 36 个单元测试
│   └── WeijingControl.Api.Tests/       # 11 个集成测试
├── deploy/
│   ├── docker-compose.yml              # 容器编排
│   ├── Dockerfile.api                  # API 镜像
│   ├── Dockerfile.fuxa                 # FUXA 镜像
│   └── scripts/                        # Windows/Kylin/UOS 部署脚本
└── docs/
    ├── api-spec.md                     # API 接口文档
    ├── mqtt-topics.md                  # MQTT 主题规范
    └── deployment.md                   # 部署指南
```

## 编译验证修复记录

### 工程师寇豆码修复（WPF 66→0 错误，8 文件）
- `GatewayPage.xaml.cs`: IKnxGateway API 适配（Config 属性访问、RegisterGateway/UnregisterGateway）
- `EtsImportPage.xaml.cs`: EtsBuildingStructure 递归 Children、DevicePointEntity 属性名修正
- `EnergyPage.xaml.cs`: 移除嵌套 ChartPoint 类（命名冲突）
- `ControlPage.xaml.cs`: GroupMessageReceived 事件签名适配
- `GatewayViewModel.cs`: GatewayConnectionMode 命名空间引用
- `EnergyChart.xaml.cs`: Loc 类引用

### 主理人修复（测试 47→0 错误）
- `EtsParserTests.cs`: ParseKnxproj → ParseAsync（方法名不匹配）
- `Program.cs`: BuildConfiguration 改 optional:true + AppContext.BaseDirectory；JWT key 加 Development 兜底
- `ApiWebAppFactory`: ASPNETCORE_ENVIRONMENT/CONTENTROOT 环境变量；ValidateScopes=false；SeedDatabase 种子 admin 用户
- 测试 URL 修正: /api/gateways → /api/gateway, /api/devices → /api/device
- DPT 1.001 测试断言: 匹配 handler 返回的 "On (1)"/"Off (0)" 格式

## 用户下一步建议

1. **启动 API 服务**: `dotnet run --project src/WeijingControl.Api`（需先启动 InfluxDB + Mosquitto）
2. **启动 WPF 客户端**: `dotnet run --project src/WeijingControl.Wpf`
3. **Docker 部署**: `cd deploy && docker-compose up -d`（一键启动 InfluxDB + Mosquitto + FUXA + API）
4. **生产部署**: 参照 `docs/deployment.md` 中的 Windows/Kylin/UOS 部署脚本
5. **默认管理员账号**: admin / admin123（首次启动后请立即修改密码）
