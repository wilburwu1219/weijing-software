# 蔚境智控 v3 商用版 — Docker 部署指南

## 概述

Docker 全栈部署包含以下 5 个服务：

| 服务 | 端口 | 说明 |
|------|------|------|
| weijing-api | 5080 | 蔚境智控 API 服务（ASP.NET Core 8.0） |
| influxdb | 8086 | InfluxDB 2.x 时序数据库 |
| mosquitto | 1883 / 9001 | MQTT Broker（TCP + WebSocket） |
| nodered | 1880 | Node-RED 可视化流程编排 |
| fuxa | 1881 | FUXA 工业组态可视化 |

## 前置要求

- Docker 24.0+
- Docker Compose v2.20+
- 可用内存 ≥ 4GB
- 可用磁盘 ≥ 10GB

## 快速启动

### 1. 配置环境变量

在 `docker/` 目录下创建 `.env` 文件（或使用默认值）：

```bash
# InfluxDB
INFLUXDB_PASSWORD=WeijingAdmin2024
INFLUXDB_TOKEN=weijing-token

# JWT
JWT_SECRET=YourCustomJwtSecretKeyHere

# FUXA
FUXA_USER=admin
FUXA_PASS=admin
```

### 2. 构建并启动

```bash
cd docker
docker compose up -d --build
```

### 3. 验证服务

```bash
# 查看容器状态
docker compose ps

# 查看日志
docker compose logs -f weijing-api

# 测试 API 健康检查
curl http://localhost:5080/health
```

### 4. 初始化系统

首次启动后，API 服务会自动创建 SQLite 数据库并初始化默认管理员账户：

- 用户名：`admin`
- 密码：`admin123`

> 请首次登录后立即修改密码。

## 服务访问地址

| 服务 | 地址 |
|------|------|
| API Swagger | http://localhost:5080/swagger |
| API 健康检查 | http://localhost:5080/health |
| InfluxDB 控制台 | http://localhost:8086 |
| Node-RED 编辑器 | http://localhost:1880 |
| FUXA 组态界面 | http://localhost:1881 |
| MQTT Broker | localhost:1883 |

## 开发模式

开发模式下使用 `docker-compose.override.yml` 自动覆盖配置：

```bash
docker compose up -d
# API 运行在开发模式，日志级别为 Debug
```

## 数据持久化

所有数据通过 Docker 命名卷持久化：

| 卷名 | 挂载点 | 说明 |
|------|--------|------|
| weijing-api-data | /data | SQLite 数据库 + 配置文件 |
| influxdb-data | /var/lib/influxdb2 | InfluxDB 时序数据 |
| mosquitto-data | /mosquitto/data | MQTT 持久化消息 |
| nodered-data | /data | Node-RED 流程配置 |
| fuxa-data | /usr/src/app/server/var | FUXA 组态项目 |

## 停止与清理

```bash
# 停止所有服务（保留数据）
docker compose down

# 停止并删除数据卷（⚠️ 不可恢复）
docker compose down -v
```

## 升级

```bash
# 拉取最新镜像
docker compose pull

# 重新构建并启动
docker compose up -d --build
```

## 故障排查

### API 容器无法启动

```bash
# 查看详细日志
docker compose logs weijing-api

# 进入容器排查
docker compose exec weijing-api bash
```

### InfluxDB 连接失败

确认 InfluxDB 健康检查通过：

```bash
docker compose exec influxdb influx ping
```

### MQTT 连接失败

检查 Mosquitto 配置和端口：

```bash
docker compose exec mosquitto mosquitto_sub -t "test/#" -v
```

### Node-RED 流程未加载

确认 flows.json 已正确挂载：

```bash
docker compose exec nodered ls /data/flows.json
```

## 生产环境建议

1. **修改默认密码**：InfluxDB、FUXA、admin 账户
2. **启用 HTTPS**：配置反向代理（Nginx/Traefik）
3. **限制 Mosquitto 匿名访问**：配置用户名/密码认证
4. **配置日志轮转**：Docker logging driver 或外部日志收集
5. **设置资源限制**：在 docker-compose.yml 中添加 `deploy.resources.limits`
6. **定期备份**：使用 `docker run --rm -v ...` 备份数据卷
