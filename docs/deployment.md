# 蔚境智控 v3 商用版 — 部署手册

> 版本：3.0.0 | 更新日期：2024-12-01

## 目录

1. [系统架构](#1-系统架构)
2. [环境要求](#2-环境要求)
3. [Docker 部署（推荐）](#3-docker-部署推荐)
4. [Windows 部署](#4-windows-部署)
5. [Linux 部署（麒麟/UOS）](#5-linux-部署麒麟uos)
6. [配置详解](#6-配置详解)
7. [初始化与首次使用](#7-初始化与首次使用)
8. [数据备份与恢复](#8-数据备份与恢复)
9. [监控与运维](#9-监控与运维)
10. [安全加固](#10-安全加固)
11. [升级指南](#11-升级指南)
12. [常见问题](#12-常见问题)

---

## 1. 系统架构

```
┌─────────────────────────────────────────────────────────┐
│                    蔚境智控 v3 全栈架构                     │
├─────────────────────────────────────────────────────────┤
│                                                         │
│  ┌──────────┐    ┌──────────┐    ┌──────────┐          │
│  │  WPF 客户端 │    │ Web 浏览器  │    │ FUXA 组态  │          │
│  │  (桌面端)  │    │ (Swagger) │    │  (可视化)  │          │
│  └─────┬────┘    └─────┬────┘    └─────┬────┘          │
│        │               │               │                │
│        └───────────────┼───────────────┘                │
│                        │                                │
│                   ┌────▼────┐                           │
│                   │ API 服务  │  ASP.NET Core 8.0       │
│                   │ (5080)  │  REST + SignalR          │
│                   └────┬────┘                           │
│          ┌─────────────┼─────────────┐                 │
│          │             │             │                  │
│    ┌─────▼─────┐ ┌────▼────┐ ┌────▼────┐              │
│    │  KNX 网关   │ │  MQTT   │ │ InfluxDB │              │
│    │ (Falcon)  │ │Bridge  │ │ (时序)   │              │
│    └─────┬─────┘ └────┬────┘ └─────────┘              │
│          │             │                                │
│    ┌─────▼─────┐ ┌────▼────┐                           │
│    │  KNX 总线   │ │Node-RED │                           │
│    │  (设备)    │ │ (流程)  │                           │
│    └───────────┘ └─────────┘                           │
│                                                         │
└─────────────────────────────────────────────────────────┘
```

### 核心组件

| 组件 | 技术栈 | 端口 | 说明 |
|------|--------|------|------|
| API 服务 | ASP.NET Core 8.0 | 5080 | REST API + SignalR WebSocket |
| SQLite | 嵌入式 | - | 设备/任务/场景/用户等关系数据 |
| InfluxDB | 2.7 | 8086 | 历史数据 + 能耗时序数据 |
| Mosquitto | 2.0 | 1883/9001 | MQTT 双向桥接 |
| Node-RED | 3.1 | 1880 | 可视化流程编排 |
| FUXA | latest | 1881 | 工业组态可视化 |

---

## 2. 环境要求

### 2.1 硬件要求

| 部署规模 | CPU | 内存 | 磁盘 | 说明 |
|----------|-----|------|------|------|
| 小型（<100 设备） | 2 核 | 4GB | 20GB | 单机部署 |
| 中型（100-1000） | 4 核 | 8GB | 50GB | 推荐 Docker |
| 大型（1000+） | 8 核 | 16GB | 100GB+ | 需独立数据库 |

### 2.2 软件要求

| 组件 | 版本要求 | 说明 |
|------|----------|------|
| 操作系统 | Windows Server 2019+ / Linux | 麒麟 V10 / 统信 UOS 兼容 |
| .NET Runtime | 8.0+ | ASP.NET Core Runtime |
| Docker（可选） | 24.0+ | 含 Docker Compose v2 |
| 浏览器 | Chrome 100+ / Edge 100+ | 访问 Swagger / FUXA |

### 2.3 网络要求

- KNX 网关与 API 服务需在同一局域网或可达网络
- 外部访问需开放 5080 端口（API）
- MQTT 客户端需能访问 1883 端口
- 端口 8086/1880/1881 可按需开放

---

## 3. Docker 部署（推荐）

### 3.1 安装 Docker

```bash
# CentOS / 麒麟
sudo yum install -y docker-ce docker-ce-cli containerd.io docker-compose-plugin
sudo systemctl start docker
sudo systemctl enable docker

# Ubuntu / 统信 UOS
sudo apt update
sudo apt install -y docker.io docker-compose-plugin
sudo systemctl start docker
sudo systemctl enable docker
```

### 3.2 部署步骤

```bash
# 1. 克隆/解压项目
cd /opt/weijing-control

# 2. 配置环境变量
cd docker
cp .env.example .env
# 编辑 .env 修改密码和密钥
vi .env

# 3. 构建并启动
docker compose up -d --build

# 4. 验证
docker compose ps
curl http://localhost:5080/health
```

### 3.3 服务验证

| 服务 | 验证地址 |
|------|----------|
| API | http://localhost:5080/health |
| Swagger | http://localhost:5080/swagger |
| InfluxDB | http://localhost:8086 |
| Node-RED | http://localhost:1880 |
| FUXA | http://localhost:1881 |

---

## 4. Windows 部署

详见 [deploy/install-windows.ps1](../deploy/install-windows.ps1)。

```powershell
# 以管理员运行
cd deploy
.\install-windows.ps1 -InstallDir "C:\WeijingControl" -Port 5080
```

---

## 5. Linux 部署（麒麟/UOS）

### 5.1 麒麟 x86

```bash
chmod +x deploy/install-kylin-x86.sh
sudo ./deploy/install-kylin-x86.sh
```

### 5.2 统信 UOS ARM

```bash
chmod +x deploy/install-uos-arm.sh
sudo ./deploy/install-uos-arm.sh
```

---

## 6. 配置详解

### 6.1 appsettings.json 配置项

```json
{
    "ConnectionStrings": {
        "Sqlite": "Data Source=/data/weijing.db"
    },
    "InfluxDB": {
        "Url": "http://localhost:8086",
        "Token": "your-influxdb-token",
        "Bucket": "weijing",
        "Org": "weijing",
        "Timeout": "30s"
    },
    "Mqtt": {
        "Broker": "localhost",
        "Port": 1883,
        "ClientId": "weijing-api",
        "Username": "",
        "Password": "",
        "TopicPrefix": "weijing"
    },
    "Jwt": {
        "SecretKey": "your-secret-key-at-least-32-chars!!",
        "Issuer": "WeijingControl",
        "Audience": "WeijingControl",
        "ExpireHours": 24,
        "RefreshWindowMinutes": 30
    },
    "Fuxa": {
        "Url": "http://localhost:1881",
        "Username": "admin",
        "Password": "admin"
    },
    "Serilog": {
        "MinimumLevel": "Information",
        "WriteTo": [
            { "Name": "Console" },
            { "Name": "File", "Args": { "path": "logs/api-.log", "rollingInterval": "Day" } }
        ]
    }
}
```

### 6.2 关键配置说明

| 配置项 | 说明 | 生产环境建议 |
|--------|------|-------------|
| `Jwt:SecretKey` | JWT 签名密钥 | 必须修改，≥ 32 字符 |
| `InfluxDB:Token` | InfluxDB 访问令牌 | 使用管理员令牌 |
| `Mqtt:Broker` | MQTT Broker 地址 | 使用实际 Broker IP |
| `Serilog:MinimumLevel` | 日志级别 | `Information` 或 `Warning` |

---

## 7. 初始化与首次使用

### 7.1 默认管理员

- 用户名：`admin`
- 密码：`admin123`

> **安全警告**：首次登录后必须立即修改密码！

### 7.2 首次配置流程

1. 登录系统（POST /api/auth/login）
2. 修改默认密码（POST /api/auth/change-password）
3. 添加 KNX 网关（POST /api/gateways）
4. 导入 ETS 项目（POST /api/ets/upload-knxproj）
5. 验证设备控制（POST /api/devices/{id}/control）
6. 配置定时任务和场景
7. 设置 FUXA 集成（可选）

---

## 8. 数据备份与恢复

### 8.1 备份

**SQLite 数据库：**
```bash
# Docker
docker compose exec weijing-api cp /data/weijing.db /tmp/backup.db
docker cp weijing-api:/tmp/backup.db ./backup/weijing-$(date +%Y%m%d).db

# 直接部署
cp /opt/weijing-control/data/weijing.db /backup/weijing-$(date +%Y%m%d).db
```

**InfluxDB 数据：**
```bash
# 导出
docker compose exec influxdb influx backup /tmp/influxdb-backup
docker cp weijing-influxdb:/tmp/influxdb-backup ./backup/influxdb-$(date +%Y%m%d)
```

### 8.2 恢复

1. 停止 API 服务
2. 替换数据库文件
3. 恢复 InfluxDB 数据
4. 启动 API 服务
5. 验证数据完整性

### 8.3 自动备份

建议配置 crontab 定时备份：

```bash
# 每天凌晨 3 点备份
0 3 * * * /opt/weijing-control/scripts/backup.sh >> /var/log/weijing-backup.log 2>&1
```

---

## 9. 监控与运维

### 9.1 日志查看

```bash
# Docker
docker compose logs -f weijing-api
docker compose logs -f --since 1h weijing-api

# systemd
journalctl -u weijing-control-api -f
journalctl -u weijing-control-api --since "2024-12-01"
```

### 9.2 健康检查

```bash
# API 健康检查
curl http://localhost:5080/health

# 容器状态
docker compose ps

# 磁盘使用
docker system df
```

### 9.3 性能监控

```bash
# 容器资源使用
docker stats

# API 进程资源
top -p $(pgrep -f WeijingControl.Api)
```

---

## 10. 安全加固

### 10.1 必须执行

1. **修改默认密码**：admin 账户和 InfluxDB admin
2. **修改 JWT SecretKey**：使用 32+ 字符随机字符串
3. **启用 MQTT 认证**：配置 Mosquitto 密码文件
4. **限制端口暴露**：仅开放必要端口
5. **配置防火墙**：限制管理端口仅内网访问

### 10.2 建议执行

1. 启用 HTTPS（配置反向代理）
2. 配置 API 速率限制
3. 启用审计日志
4. 定期更新系统和依赖
5. 配置日志轮转

---

## 11. 升级指南

### 11.1 Docker 升级

```bash
cd docker
docker compose down
git pull  # 或解压新版本
docker compose up -d --build
```

### 11.2 直接部署升级

```bash
# 停止服务
systemctl stop weijing-control-api

# 备份数据
cp /opt/weijing-control/data/weijing.db /backup/weijing-pre-upgrade.db

# 更新代码并重新构建
cd /opt/weijing-control/src/WeijingControl.Api
dotnet publish -c Release -o /opt/weijing-control --nologo

# 启动服务
systemctl start weijing-control-api
```

### 11.3 数据库迁移

如果新版本包含数据库 Schema 变更，API 服务启动时会自动执行 EF Core 迁移。如需手动迁移：

```bash
cd /opt/weijing-control
dotnet ef database update --project src/WeijingControl.Core
```

---

## 12. 常见问题

### Q1: API 服务无法启动

**排查步骤：**
1. 检查日志：`journalctl -u weijing-control-api` 或 `docker compose logs weijing-api`
2. 检查端口占用：`netstat -tlnp | grep 5080`
3. 检查配置文件格式：JSON 语法是否正确
4. 检查权限：服务用户对安装目录的读写权限

### Q2: KNX 网关连接失败

**排查步骤：**
1. 检查网络连通性：`ping {gateway_ip}`
2. 检查端口可达性：`telnet {gateway_ip} 3671`
3. 确认网关类型和连接字符串格式
4. 检查 KNX 网关是否允许当前 IP 连接

### Q3: InfluxDB 写入失败

**排查步骤：**
1. 检查 InfluxDB 服务状态：`docker compose ps influxdb`
2. 验证 Token 有效性：`influx auth list`
3. 检查 Bucket 是否存在：`influx bucket list`
4. 检查网络连接：API 容器到 InfluxDB 容器的网络连通性

### Q4: MQTT 桥接不工作

**排查步骤：**
1. 检查 Mosquitto 服务状态
2. 使用 MQTT 客户端工具（如 MQTT Explorer）测试连接
3. 检查主题命名是否正确
4. 查看 API 日志中的 MQTT 连接和订阅信息

### Q5: ETS 导入失败

**排查步骤：**
1. 确认 .knxproj 文件未损坏
2. 确认 knxkeys 密码正确
3. 检查 API 日志中的解析错误信息
4. 确认 Falcon SDK 在当前平台可用

### Q6: ARM64 平台 Falcon SDK 报错

**解决方案：**
KNX Falcon SDK 在 ARM64 平台可能需要额外的 libusb 依赖：
```bash
sudo apt install -y libusb-1.0-0-dev
```
如果 Falcon SDK 完全不支持 ARM64，knxkeys 解密将降级为 AES-256-CBC 模式或标记为 `IsSupported()=false`。

---

## 附录 A：端口清单

| 端口 | 服务 | 协议 | 说明 |
|------|------|------|------|
| 5080 | API | HTTP | REST API + Swagger |
| 8086 | InfluxDB | HTTP | 时序数据库 |
| 1883 | Mosquitto | MQTT | TCP MQTT |
| 9001 | Mosquitto | WS | WebSocket MQTT |
| 1880 | Node-RED | HTTP | 流程编辑器 |
| 1881 | FUXA | HTTP | 组态可视化 |

## 附录 B：默认账户

| 服务 | 用户名 | 密码 |
|------|--------|------|
| 蔚境智控 API | admin | admin123 |
| InfluxDB | admin | WeijingAdmin2024 |
| FUXA | admin | admin |
| Node-RED | - | 无（首次配置） |

> **所有默认密码必须在生产环境中修改！**
