# FUXA 预置组态组件包（蔚境预置组态）

本目录提供一份可直接导入 FUXA 的**预置组态项目**，用于快速搭建 KNX 设备的可视化监控界面。
项目随 `docker-compose` 挂载进 FUXA 的项目目录，启动后开箱即用。

## 1. 目录结构

```
docker/fuxa/
├── README.md                       # 本说明
├── config.json                     # FUXA 运行配置（既有）
└── projects/
    └── weijing-preset/             # 预置项目（只读挂载）
        ├── fuxap.json              # FUXA 项目元数据
        ├── assets/
        │   └── floorplan.svg       # 楼层平面图占位图（替换为真实图纸）
        └── views/
            └── home/
                └── view.json       # 主视图：平面图 + 灯/空调/窗帘/传感器组件
```

## 2. 自动挂载（默认方案）

`docker/docker-compose.yml` 的 `fuxa` 服务已在 `volumes:` 下新增：

```yaml
      - ./fuxa/projects:/usr/src/app/server/var/projects:ro
```

启动方式：

```bash
cd docker
docker compose up -d fuxa
```

访问 http://localhost:1881 （默认账号 `admin` / `admin`），在顶部「项目」列表中即可看到 **蔚境预置组态**，打开 `home` 视图即可看到组态。

> 该挂载为 **只读（`:ro`）**，目的是避免 FUXA 把运行时产物写回仓库、污染版本控制。
> 因此：预置项目本身可被 FUXA 打开/查看，但 FUXA 无法把改动保存回该目录（写操作会被拒绝）。

## 3. 关于与 `fuxa-data` 命名卷的共存

`fuxa` 服务同时挂载了命名卷 `fuxa-data:/usr/src/app/server/var`（FUXA 自身数据，含它自己保存的项目）。
由于本预置项目以 **子路径** `server/var/projects` 只读挂载，会**覆盖**该命名卷下的 `projects` 目录，因此：

- 在全新部署（命名卷尚无数据）时，FUXA 的「项目」列表只显示本预置项目，行为正常；
- 若你希望 FUXA **既能看到预置项目、又能保存自己的其它项目**，请改用下面的「手动复制方案」。

### 手动复制方案（二选一）

在 `docker compose up -d fuxa` 启动、且 FUXA 已生成 `fuxa-data` 卷之后，把预置项目复制进卷内：

```bash
# 找到 fuxa 容器
CID=$(docker ps -qf name=weijing-fuxa)
# 复制预置项目进容器项目目录
docker cp docker/fuxa/projects/weijing-preset "$CID":/usr/src/app/server/var/projects/weijing-preset
```

复制后该目录变为 FUXA 可写区域，可正常保存修改。（此时可从 `docker-compose.yml` 移除那行 `:ro` 挂载，避免重复。）

## 4. 组件与 MQTT 主题绑定

视图内 4 类组件均按 `docs/mqtt-topics.md` 规范绑定，与 Node-RED / 蔚境 API 的 MQTT 桥接一致：

| 组件 | 类型 | 状态订阅（只读） | 控制下发 |
|------|------|------------------|----------|
| 客厅主灯 | button | `weijing/status/gateway-001/1/0/1` | `weijing/control/gateway-001/1/0/1` |
| 客厅空调 | slider | `weijing/status/gateway-001/1/0/2` | `weijing/control/gateway-001/1/0/2` |
| 客厅窗帘 | button | `weijing/status/gateway-001/1/0/3` | `weijing/control/gateway-001/1/0/3` |
| 客厅空气质量 | gauge（只读） | `weijing/status/gateway-001/1/0/4` | —（传感器，无控制） |

- 状态主题 `weijing/status/{gatewayId}/{groupAddress}`：QoS 1、Retain，用于实时显示设备状态。
- 控制主题 `weijing/control/{gatewayId}/{groupAddress}`：下发 KNX Write 指令。

> 示例 `gatewayId=gateway-001`，组地址 `1/0/1`…`1/0/4`，按需替换为真实网关与组地址。

## 5. 自定义

1. **替换平面图**：用真实楼层图纸覆盖 `assets/floorplan.svg`（保持同名，或同步修改 `view.json` 中 `bg-floorplan` 的 `properties.src`）。
2. **增删组件**：在 `view.json` 的 `items` 数组中添加/删除组件；每个组件至少包含
   `id` / `type` / `position` / `size` / `properties` / `bindings`。
3. **绑定其他设备**：复制现有组件，仅修改 `bindings` 里的 `topic`（状态与控制成对修改）。

## 6. 真机复核提示（重要）

本组件包为**静态资产**，无法在 CI / 沙箱中运行 FUXA 验证。其 JSON 结构按 FUXA 通用 schema 产出，
以下字段建议在实际 FUXA 实例中确认：

- `bindings[].type`：本包使用 `"mqtt"`，个别 FUXA 版本亦支持；
- `bindings[].topic` 与 `bindings[].signal`：本包用 `topic` + `signal: "value" | "set"`
  （`value`=订阅显示，`set`=变更时发布）。若你的 FUXA 版本使用 `tag` 而非 `topic`、或 `signal` 取值为 `act`，
  请对应调整字段名。
- `type: "image"` 的 `properties.src` 指向 `assets/floorplan.svg`：若 FUXA 要求资源经其资源库托管，
  请将该 SVG 通过 FUXA 资源上传后再引用其资源路径。

导入后请于真实 FUXA 中打开 `home` 视图，确认组件显示、绑定生效、状态/控制主题联通无误。
