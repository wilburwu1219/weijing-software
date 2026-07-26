# 蔚境智控 v3 商用版 — 跨平台部署指南

## 部署方式概览

| 部署方式 | 适用场景 | 脚本/文件 |
|----------|----------|-----------|
| Docker 全栈 | 开发 / 测试 / 快速部署 | `docker/docker-compose.yml` |
| Windows 服务 | 生产环境（Windows Server） | `deploy/install-windows.ps1` |
| 麒麟 OS (x86) | 国产化要求（x86） | `deploy/install-kylin-x86.sh` |
| 统信 UOS (ARM) | 国产化要求（ARM） | `deploy/install-uos-arm.sh` |

---

## 一、Windows 部署

### 前置要求

- Windows Server 2019 / Windows 10 / Windows 11
- .NET 8 ASP.NET Core Runtime（脚本自动安装）
- 管理员权限

### 安装步骤

```powershell
# 以管理员身份运行 PowerShell
cd deploy
.\install-windows.ps1

# 自定义安装路径和服务名
.\install-windows.ps1 -InstallDir "D:\WeijingControl" -ServiceName "WeijingApi" -Port 5080
```

### 服务管理

```powershell
# 启动 / 停止 / 重启
Start-Service WeijingControlApi
Stop-Service WeijingControlApi
Restart-Service WeijingControlApi

# 查看状态
Get-Service WeijingControlApi

# 查看日志
Get-Content "C:\WeijingControl\logs\api-*.log" -Tail 50 -Wait
```

### 卸载

```powershell
Stop-Service WeijingControlApi
sc.exe delete WeijingControlApi
Remove-Item -Recurse -Force "C:\WeijingControl"
```

---

## 二、麒麟 OS (x86_64) 部署

### 前置要求

- 银河麒麟 V10 SP1/SP3 (x86_64)
- root 权限
- 网络连接（安装 .NET Runtime）

### 安装步骤

```bash
# 赋予执行权限
chmod +x deploy/install-kylin-x86.sh

# 以 root 运行
sudo ./deploy/install-kylin-x86.sh
```

### 服务管理

```bash
# 启动 / 停止 / 重启
systemctl start weijing-control-api
systemctl stop weijing-control-api
systemctl restart weijing-control-api

# 查看状态
systemctl status weijing-control-api

# 查看日志
journalctl -u weijing-control-api -f
```

### 卸载

```bash
systemctl stop weijing-control-api
systemctl disable weijing-control-api
rm /etc/systemd/system/weijing-control-api.service
systemctl daemon-reload
rm -rf /opt/weijing-control
userdel weijing
```

---

## 三、统信 UOS (ARM64) 部署

### 前置要求

- 统信 UOS V20 SP1/SP3 (aarch64)
- root 权限
- 内存 ≥ 2GB（ARM64 平台建议）

### 安装步骤

```bash
# 赋予执行权限
chmod +x deploy/install-uos-arm.sh

# 以 root 运行
sudo ./deploy/install-uos-arm.sh
```

### ARM64 注意事项

1. **原生编译**：脚本使用 `linux-arm64` RID 进行原生编译，无需额外运行时
2. **内存优化**：systemd 服务中配置了 `DOTNET_GCHeapHardLimit` 限制 GC 堆大小
3. **Falcon SDK 兼容性**：KNX Falcon SDK 在 ARM64 上可能需要额外的 libusb 依赖：
   ```bash
   apt install -y libusb-1.0-0-dev
   ```

### 服务管理

与麒麟 OS 相同，使用 `systemctl` 命令。

---

## 四、Docker 部署

详见 [docker/README.md](../docker/README.md)。

```bash
cd docker
docker compose up -d --build
```

---

## 五、通用配置说明

### 配置文件

所有部署方式的配置文件均为 `appsettings.Production.json`：

| 配置项 | 说明 | 默认值 |
|--------|------|--------|
| `ConnectionStrings:Sqlite` | SQLite 数据库路径 | `Data Source=/data/weijing.db` |
| `InfluxDB:Url` | InfluxDB 地址 | `http://localhost:8086` |
| `InfluxDB:Token` | InfluxDB 令牌 | `weijing-token` |
| `Mqtt:Broker` | MQTT Broker 地址 | `localhost` |
| `Mqtt:Port` | MQTT 端口 | `1883` |
| `Jwt:SecretKey` | JWT 签名密钥 | （生产环境必须修改） |
| `Jwt:ExpireHours` | Token 过期时间（小时） | `24` |

### 默认管理员

所有部署方式的默认管理员账户：

- 用户名：`admin`
- 密码：`admin123`

> **安全警告**：首次登录后必须立即修改密码！

### 端口说明

| 端口 | 服务 | 协议 |
|------|------|------|
| 5080 | API HTTP | TCP |
| 8086 | InfluxDB | TCP |
| 1883 | MQTT TCP | TCP |
| 9001 | MQTT WebSocket | TCP |
| 1880 | Node-RED | TCP |
| 1881 | FUXA | TCP |

---

## 六、升级流程

### Windows

```powershell
# 停止服务
Stop-Service WeijingControlApi

# 重新运行安装脚本（会自动构建最新代码）
.\install-windows.ps1

# 或手动覆盖文件后重启
Start-Service WeijingControlApi
```

### Linux

```bash
# 停止服务
sudo systemctl stop weijing-control-api

# 重新构建并部署
cd /path/to/project/src/WeijingControl.Api
sudo dotnet publish -c Release -o /opt/weijing-control --nologo

# 重启服务
sudo systemctl start weijing-control-api
```

### Docker

```bash
cd docker
docker compose pull
docker compose up -d --build
```

---

## 七、数据备份与恢复

### 备份

**Windows:**
```powershell
Copy-Item "C:\WeijingControl\data\weijing.db" "D:\Backup\weijing-$(Get-Date -Format 'yyyyMMdd').db"
```

**Linux:**
```bash
cp /opt/weijing-control/data/weijing.db /backup/weijing-$(date +%Y%m%d).db
```

**Docker:**
```bash
docker compose exec weijing-api cp /data/weijing.db /tmp/weijing.db
docker cp weijing-api:/tmp/weijing.db ./backup/weijing-$(date +%Y%m%d).db
```

### 恢复

1. 停止服务
2. 替换 `weijing.db` 文件
3. 启动服务

---

## 八、故障排查

| 问题 | 排查方法 |
|------|----------|
| 服务无法启动 | 检查日志文件 / journalctl |
| 端口被占用 | `netstat -tlnp` / `Get-NetTCPConnection` |
| InfluxDB 连接失败 | 检查 InfluxDB 服务状态和 Token |
| MQTT 连接失败 | 检查 Mosquitto 配置和端口 |
| KNX 网关连接失败 | 检查网络连通性和 KNX 网关 IP |
| 权限不足 | 检查服务用户对安装目录的读写权限 |
