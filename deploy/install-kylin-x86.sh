#!/bin/bash
# =============================================================================
# 蔚境智控 v3 商用版 — 麒麟 OS x86 安装脚本
# =============================================================================
# 适用系统：银河麒麟 V10 SP1/SP3 (x86_64)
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
DOTNET_VERSION="8.0"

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
# 步骤 2：检查系统版本
# -----------------------------------------------------------------------------
log_info "正在检查系统版本..."
if [ -f /etc/kylin-build ]; then
    KYLIN_VERSION=$(cat /etc/kylin-build | head -1)
    log_ok "检测到银河麒麟系统: $KYLIN_VERSION"
elif [ -f /etc/os-release ]; then
    . /etc/os-release
    log_ok "检测到系统: $PRETTY_NAME"
else
    log_warn "无法检测系统版本，继续安装..."
fi

ARCH=$(uname -m)
log_info "系统架构: $ARCH"
if [ "$ARCH" != "x86_64" ]; then
    log_warn "此脚本面向 x86_64 架构，当前架构为 $ARCH"
    log_warn "如需 ARM 架构安装，请使用 install-uos-arm.sh"
fi

# -----------------------------------------------------------------------------
# 步骤 3：安装 .NET 8 Runtime
# -----------------------------------------------------------------------------
log_info "正在检查 .NET 8 Runtime..."
if command -v dotnet &>/dev/null; then
    DOTNET_VER=$(dotnet --list-runtimes 2>/dev/null | grep "Microsoft.AspNetCore.App 8\." | head -1)
    if [ -n "$DOTNET_VER" ]; then
        log_ok ".NET 8 Runtime 已安装: $DOTNET_VER"
    else
        log_warn ".NET 已安装但缺少 ASP.NET Core 8 Runtime"
        log_info "正在安装 ASP.NET Core 8 Runtime..."
        # 麒麟系统使用 yum/dnf
        if command -v dnf &>/dev/null; then
            dnf install -y aspnetcore-runtime-8.0 2>/dev/null || {
                log_warn "包管理器未找到 ASP.NET Core 8，尝试手动安装..."
                install_dotnet_manual
            }
        elif command -v yum &>/dev/null; then
            yum install -y aspnetcore-runtime-8.0 2>/dev/null || {
                log_warn "包管理器未找到 ASP.NET Core 8，尝试手动安装..."
                install_dotnet_manual
            }
        else
            install_dotnet_manual
        fi
    fi
else
    log_info ".NET 未安装，正在安装 .NET 8..."
    # 添加 Microsoft 包源
    rpm -Uvh "https://packages.microsoft.com/config/centos/8/packages-microsoft-prod.rpm" 2>/dev/null || true
    if command -v dnf &>/dev/null; then
        dnf install -y dotnet-sdk-8.0
    elif command -v yum &>/dev/null; then
        yum install -y dotnet-sdk-8.0
    else
        install_dotnet_manual
    fi
    log_ok ".NET 8 安装完成"
fi

# 手动安装 .NET 的兜底函数
install_dotnet_manual() {
    log_info "通过脚本手动安装 .NET 8..."
    curl -fsSL "https://dot.net/v1/dotnet-install.sh" -o /tmp/dotnet-install.sh
    chmod +x /tmp/dotnet-install.sh
    /tmp/dotnet-install.sh --channel 8.0 --runtime aspnetcore --install-dir /usr/share/dotnet
    ln -sf /usr/share/dotnet/dotnet /usr/bin/dotnet
    log_ok ".NET 8 Runtime 手动安装完成"
}

# -----------------------------------------------------------------------------
# 步骤 4：创建系统用户
# -----------------------------------------------------------------------------
log_info "正在创建服务用户: $SERVICE_USER"
if ! id "$SERVICE_USER" &>/dev/null; then
    useradd --system --no-create-home --shell /sbin/nologin "$SERVICE_USER"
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
# 步骤 6：构建并部署程序
# -----------------------------------------------------------------------------
log_info "正在构建 API 服务..."
cd "$PROJECT_ROOT/src/WeijingControl.Api"
dotnet publish -c Release -o "$INSTALL_DIR" --nologo 2>/dev/null
log_ok "API 构建完成"

# 设置权限
chown -R "$SERVICE_USER":"$SERVICE_USER" "$INSTALL_DIR"
chmod -R 755 "$INSTALL_DIR"

# -----------------------------------------------------------------------------
# 步骤 7：生成配置文件
# -----------------------------------------------------------------------------
log_info "正在生成配置文件..."
cat > "$INSTALL_DIR/appsettings.Production.json" << EOF
{
    "ConnectionStrings": {
        "Sqlite": "Data Source=$DATA_DIR/weijing.db"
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
            { "Name": "File", "Args": { "path": "$LOG_DIR/api-.log", "rollingInterval": "Day" } }
        ]
    }
}
EOF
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
Description=Weijing Control v3 API Service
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
StandardOutput=journal
StandardError=journal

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
if command -v firewall-cmd &>/dev/null; then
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
log_ok   "  蔚境智控 v3 安装完成！"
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
