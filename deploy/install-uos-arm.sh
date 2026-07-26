#!/bin/bash
# =============================================================================
# 蔚境智控 v3 商用版 — 统信 UOS ARM 安装脚本
# =============================================================================
# 适用系统：统信 UOS V20 SP1/SP3 (aarch64 / ARM64)
# 前置条件：root 权限
# =============================================================================

set -e

# -----------------------------------------------------------------------------
# 全局变量
# -----------------------------------------------------------------------------
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
PROJECT_ROOT="$(dirname "$SCRIPT_DIR")"
INSTALL_DIR="/opt/weijing-control"
DATA_DIR="${INSTALL_DIR}/data"
LOG_DIR="${INSTALL_DIR}/logs"
SERVICE_NAME="weijing-control-api"
SERVICE_USER="weijing"
PORT=5080

# -----------------------------------------------------------------------------
# 日志函数
# -----------------------------------------------------------------------------
log_info()  { echo -e "\033[36m[$(date '+%Y-%m-%d %H:%M:%S')] [INFO]  $1\033[0m"; }
log_ok()    { echo -e "\033[32m[$(date '+%Y-%m-%d %H:%M:%S')] [OK]    $1\033[0m"; }
log_warn()  { echo -e "\033[33m[$(date '+%Y-%m-%d %H:%M:%S')] [WARN]  $1\033[0m"; }
log_error() { echo -e "\033[31m[$(date '+%Y-%m-%d %H:%M:%S')] [ERROR] $1\033[0m"; }

# -----------------------------------------------------------------------------
# 步骤 1：检查 root 权限
# -----------------------------------------------------------------------------
log_info "正在检查 root 权限..."
if [ "$(id -u)" -ne 0 ]; then
    log_error "请以 root 用户运行此脚本！"
    log_error "使用: sudo $0"
    exit 1
fi
log_ok "root 权限验证通过"

# -----------------------------------------------------------------------------
# 步骤 2：检查系统版本和架构
# -----------------------------------------------------------------------------
log_info "正在检查系统版本..."
ARCH=$(uname -m)
log_info "系统架构: $ARCH"

if [ "$ARCH" != "aarch64" ] && [ "$ARCH" != "arm64" ]; then
    log_warn "此脚本面向 ARM64 (aarch64) 架构，当前架构为 $ARCH"
    log_warn "如需 x86 架构安装，请使用 install-kylin-x86.sh"
fi

if [ -f /etc/os-release ]; then
    . /etc/os-release
    log_ok "检测到系统: $PRETTY_NAME"
    if echo "$PRETTY_NAME" | grep -qi "UOS\|统信\|Deepin"; then
        log_ok "统信 UOS 系统确认"
    fi
fi

# -----------------------------------------------------------------------------
# 步骤 3：安装 .NET 8 Runtime (ARM64)
# -----------------------------------------------------------------------------
log_info "正在检查 .NET 8 Runtime..."
if command -v dotnet &>/dev/null; then
    DOTNET_VER=$(dotnet --list-runtimes 2>/dev/null | grep "Microsoft.AspNetCore.App 8\." | head -1)
    if [ -n "$DOTNET_VER" ]; then
        log_ok ".NET 8 Runtime 已安装: $DOTNET_VER"
    else
        log_warn ".NET 已安装但缺少 ASP.NET Core 8 Runtime"
        install_dotnet_manual
    fi
else
    log_info ".NET 未安装，正在安装 .NET 8 ARM64 Runtime..."
    # 尝试通过 apt 安装（统信 UOS 基于 Debian）
    if command -v apt &>/dev/null; then
        # 添加 Microsoft 包源
        wget -q "https://packages.microsoft.com/config/debian/11/packages-microsoft-prod.deb" -O /tmp/packages-microsoft-prod.deb 2>/dev/null || true
        dpkg -i /tmp/packages-microsoft-prod.deb 2>/dev/null || true
        apt-get update -qq 2>/dev/null
        apt-get install -y -qq dotnet-sdk-8.0 2>/dev/null || {
            log_warn "包管理器安装失败，尝试手动安装..."
            install_dotnet_manual
        }
    else
        install_dotnet_manual
    fi
    log_ok ".NET 8 安装完成"
fi

# 手动安装 .NET 8 (ARM64) 的兜底函数
install_dotnet_manual() {
    log_info "通过脚本手动安装 .NET 8 ARM64..."
    curl -fsSL "https://dot.net/v1/dotnet-install.sh" -o /tmp/dotnet-install.sh
    chmod +x /tmp/dotnet-install.sh
    /tmp/dotnet-install.sh --channel 8.0 --runtime aspnetcore --install-dir /usr/share/dotnet
    ln -sf /usr/share/dotnet/dotnet /usr/bin/dotnet

    # 验证安装
    if command -v dotnet &>/dev/null; then
        log_ok ".NET 8 ARM64 Runtime 手动安装完成"
    else
        log_error ".NET 8 安装失败！请手动安装后重试。"
        log_error "下载地址: https://dotnet.microsoft.com/download/dotnet/8.0"
        exit 1
    fi
}

# -----------------------------------------------------------------------------
# 步骤 4：创建系统用户
# -----------------------------------------------------------------------------
log_info "正在创建服务用户: $SERVICE_USER"
if ! id "$SERVICE_USER" &>/dev/null; then
    useradd --system --no-create-home --shell /usr/sbin/nologin "$SERVICE_USER"
    log_ok "用户 $SERVICE_USER 创建完成"
else
    log_warn "用户 $SERVICE_USER 已存在"
fi

# -----------------------------------------------------------------------------
# 步骤 5：创建安装目录
# -----------------------------------------------------------------------------
log_info "正在创建安装目录: $INSTALL_DIR"
mkdir -p "$INSTALL_DIR"
mkdir -p "$DATA_DIR"
mkdir -p "$LOG_DIR"

# -----------------------------------------------------------------------------
# 步骤 6：构建并部署程序（ARM64 原生编译）
# -----------------------------------------------------------------------------
log_info "正在构建 API 服务（ARM64 原生）..."
cd "$PROJECT_ROOT/src/WeijingControl.Api"

# 设置 RID 为 ARM64
DOTNET_RUNTIME_ID="linux-arm64"
dotnet publish -c Release -r "$DOTNET_RUNTIME_ID" --self-contained false -o "$INSTALL_DIR" --nologo 2>/dev/null
log_ok "API 构建（ARM64）完成"

# 设置权限
chown -R "$SERVICE_USER":"$SERVICE_USER" "$INSTALL_DIR"
chmod -R 755 "$INSTALL_DIR"

# -----------------------------------------------------------------------------
# 步骤 7：生成配置文件
# -----------------------------------------------------------------------------
log_info "正在生成配置文件..."
cat > "$INSTALL_DIR/appsettings.Production.json" << 'CONFIGEOF'
{
    "ConnectionStrings": {
        "Sqlite": "Data Source=/opt/weijing-control/data/weijing.db"
    },
    "InfluxDB": {
        "Url": "http://localhost:8086",
        "Token": "weijing-token",
        "Bucket": "weijing",
        "Org": "weijing"
    },
    "Mqtt": {
        "Broker": "localhost",
        "Port": 1883,
        "ClientId": "weijing-api"
    },
    "Jwt": {
        "SecretKey": "WeijingControl2024SecureKeyForJwtTokenGeneration!",
        "Issuer": "WeijingControl",
        "Audience": "WeijingControl",
        "ExpireHours": 24
    },
    "Serilog": {
        "MinimumLevel": "Information",
        "WriteTo": [
            { "Name": "Console" },
            { "Name": "File", "Args": { "path": "/opt/weijing-control/logs/api-.log", "rollingInterval": "Day" } }
        ]
    }
}
CONFIGEOF
chown "$SERVICE_USER":"$SERVICE_USER" "$INSTALL_DIR/appsettings.Production.json"
log_ok "配置文件生成完成"

# -----------------------------------------------------------------------------
# 步骤 8：注册 systemd 服务
# -----------------------------------------------------------------------------
log_info "正在注册 systemd 服务: $SERVICE_NAME"

# 查找 dotnet 路径
DOTNET_BIN=$(which dotnet 2>/dev/null || echo "/usr/bin/dotnet")
DLL_PATH="$INSTALL_DIR/WeijingControl.Api.dll"

cat > "/etc/systemd/system/${SERVICE_NAME}.service" << EOF
[Unit]
Description=Weijing Control v3 API Service (ARM64)
Documentation=https://weijing.example.com/docs
After=network.target

[Service]
Type=simple
User=$SERVICE_USER
Group=$SERVICE_USER
WorkingDirectory=$INSTALL_DIR
ExecStart=$DOTNET_BIN $DLL_PATH
Restart=always
RestartSec=5
KillSignal=SIGINT
TimeoutStopSec=30
Environment=ASPNETCORE_ENVIRONMENT=Production
Environment=ASPNETCORE_URLS=http://+:$PORT
Environment=DOTNET_RUNNING_IN_CONTAINER=false
Environment=DOTNET_PRINT_TELEMETRY_MESSAGE=false
Environment=DOTNET_System_Globalization_Invariant=false
StandardOutput=journal
StandardError=journal

# ARM64 内存优化
Environment=DOTNET_GCHeapHardLimit=0x40000000
Environment=DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false

[Install]
WantedBy=multi-user.target
EOF

# 重新加载 systemd 并启用服务
systemctl daemon-reload
systemctl enable "$SERVICE_NAME"
log_ok "systemd 服务注册完成"

# -----------------------------------------------------------------------------
# 步骤 9：配置防火墙
# -----------------------------------------------------------------------------
log_info "正在配置防火墙规则（端口 $PORT）..."
if command -v ufw &>/dev/null; then
    ufw allow "$PORT/tcp" 2>/dev/null || true
    log_ok "UFW 规则配置完成"
elif command -v firewall-cmd &>/dev/null; then
    firewall-cmd --permanent --add-port="$PORT/tcp" 2>/dev/null || true
    firewall-cmd --reload 2>/dev/null || true
    log_ok "firewalld 规则配置完成"
elif command -v iptables &>/dev/null; then
    iptables -I INPUT -p tcp --dport "$PORT" -j ACCEPT 2>/dev/null || true
    log_ok "iptables 规则配置完成"
else
    log_warn "未检测到防火墙，跳过防火墙配置"
fi

# -----------------------------------------------------------------------------
# 步骤 10：启动服务
# -----------------------------------------------------------------------------
log_info "正在启动服务: $SERVICE_NAME"
systemctl start "$SERVICE_NAME"
sleep 3

SERVICE_STATUS=$(systemctl is-active "$SERVICE_NAME")
if [ "$SERVICE_STATUS" = "active" ]; then
    log_ok "服务启动成功！状态: active"
else
    log_error "服务启动失败！状态: $SERVICE_STATUS"
    log_error "请查看日志: journalctl -u $SERVICE_NAME -f"
    exit 1
fi

# -----------------------------------------------------------------------------
# 步骤 11：验证服务
# -----------------------------------------------------------------------------
log_info "正在验证服务可用性..."
sleep 5
HEALTH_RESPONSE=$(curl -s -o /dev/null -w "%{http_code}" "http://localhost:$PORT/health" 2>/dev/null || echo "000")
if [ "$HEALTH_RESPONSE" = "200" ]; then
    log_ok "服务健康检查通过！"
else
    log_warn "健康检查返回: $HEALTH_RESPONSE（服务可能仍在初始化）"
fi

# -----------------------------------------------------------------------------
# 安装完成总结
# -----------------------------------------------------------------------------
echo ""
log_info "========================================"
log_ok   "  蔚境智控 v3 安装完成！（ARM64）"
log_info "========================================"
echo ""
log_info "安装目录:    $INSTALL_DIR"
log_info "数据目录:    $DATA_DIR"
log_info "日志目录:    $LOG_DIR"
log_info "服务名称:    $SERVICE_NAME"
log_info "API 地址:    http://localhost:$PORT"
log_info "Swagger:     http://localhost:$PORT/swagger"
log_info "默认账户:    admin / admin123"
echo ""
log_info "管理命令:"
log_info "  启动服务:   systemctl start $SERVICE_NAME"
log_info "  停止服务:   systemctl stop $SERVICE_NAME"
log_info "  重启服务:   systemctl restart $SERVICE_NAME"
log_info "  查看状态:   systemctl status $SERVICE_NAME"
log_info "  查看日志:   journalctl -u $SERVICE_NAME -f"
echo ""
log_warn "请首次登录后立即修改默认密码！"
log_warn "ARM64 平台建议内存 ≥ 2GB"
