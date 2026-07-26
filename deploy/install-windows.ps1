<#
.SYNOPSIS
    蔚境智控 v3 商用版 — Windows 一键安装脚本
.DESCRIPTION
    本脚本完成以下操作：
    1. 检查系统环境（.NET 8 Runtime、ASP.NET Core 8 Runtime）
    2. 创建安装目录与服务目录
    3. 复制程序文件
    4. 注册 Windows 服务（通过 sc.exe 或 NSSM）
    5. 配置防火墙规则
    6. 启动服务并验证
.PARAMETER InstallDir
    安装目录，默认 C:\WeijingControl
.PARAMETER ServiceName
    Windows 服务名称，默认 WeijingControlApi
.EXAMPLE
    .\install-windows.ps1 -InstallDir "D:\WeijingControl" -ServiceName "WeijingApi"
#>

param(
    [string]$InstallDir = "C:\WeijingControl",
    [string]$ServiceName = "WeijingControlApi",
    [int]$Port = 5080
)

# =============================================================================
# 全局变量
# =============================================================================
$ErrorActionPreference = "Stop"
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$ProjectRoot = Split-Path -Parent $ScriptDir
$ApiPublishDir = Join-Path $ProjectRoot "src\WeijingControl.Api\bin\Release\net8.0\publish"
$CoreDllDir = Join-Path $ProjectRoot "src\WeijingControl.Core\bin\Release\net8.0"

# =============================================================================
# 日志函数
# =============================================================================
function Write-Log {
    param([string]$Message, [string]$Level = "INFO")
    $timestamp = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
    $color = switch ($Level) {
        "INFO"  { "Cyan" }
        "WARN"  { "Yellow" }
        "ERROR" { "Red" }
        "OK"    { "Green" }
        default { "White" }
    }
    Write-Host "[$timestamp] [$Level] $Message" -ForegroundColor $color
}

# =============================================================================
# 步骤 1：检查管理员权限
# =============================================================================
Write-Log "正在检查管理员权限..." "INFO"
$currentUser = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $currentUser.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Log "请以管理员身份运行此脚本！" "ERROR"
    exit 1
}
Write-Log "管理员权限验证通过" "OK"

# =============================================================================
# 步骤 2：检查 .NET 8 Runtime
# =============================================================================
Write-Log "正在检查 .NET 8 Runtime..." "INFO"

$dotnetPath = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if ($dotnetPath) {
    $dotnetVersion = & dotnet --list-runtimes 2>$null | Select-String "Microsoft.AspNetCore.App 8\."
    if ($dotnetVersion) {
        Write-Log "ASP.NET Core 8 Runtime 已安装: $dotnetVersion" "OK"
    } else {
        Write-Log "ASP.NET Core 8 Runtime 未安装，正在下载安装..." "WARN"
        $installerUrl = "https://dotnetcli.azureedge.net/dotnet/aspnetcore/Runtime/8.0.10/aspnetcore-runtime-8.0.10-win-x64.exe"
        $installerPath = "$env:TEMP\dotnet-aspnet-runtime-8.exe"
        Invoke-WebRequest -Uri $installerUrl -OutFile $installerPath -UseBasicParsing
        Start-Process -FilePath $installerPath -ArgumentList "/quiet", "/norestart" -Wait
        Write-Log ".NET 8 Runtime 安装完成" "OK"
    }
} else {
    Write-Log ".NET 未安装，正在下载安装 .NET 8 SDK..." "WARN"
    $installerUrl = "https://dotnetcli.azureedge.net/dotnet/aspnetcore/Runtime/8.0.10/aspnetcore-runtime-8.0.10-win-x64.exe"
    $installerPath = "$env:TEMP\dotnet-aspnet-runtime-8.exe"
    Invoke-WebRequest -Uri $installerUrl -OutFile $installerPath -UseBasicParsing
    Start-Process -FilePath $installerPath -ArgumentList "/quiet", "/norestart" -Wait
    Write-Log ".NET 8 Runtime 安装完成" "OK"
}

# =============================================================================
# 步骤 3：创建安装目录
# =============================================================================
Write-Log "正在创建安装目录: $InstallDir" "INFO"
$dataDir = Join-Path $InstallDir "data"
$logDir = Join-Path $InstallDir "logs"

New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
New-Item -ItemType Directory -Force -Path $dataDir | Out-Null
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

Write-Log "安装目录创建完成" "OK"

# =============================================================================
# 步骤 4：构建并复制程序文件
# =============================================================================
Write-Log "正在构建 API 服务..." "INFO"
Push-Location (Join-Path $ProjectRoot "src\WeijingControl.Api")
& dotnet publish -c Release -o $InstallDir --nologo -v quiet
Pop-Location

if ($LASTEXITCODE -ne 0) {
    Write-Log "API 构建失败！请检查源码。" "ERROR"
    exit 1
}
Write-Log "API 构建完成" "OK"

# 复制 Core 依赖 DLL（如果未包含在 publish 中）
if (Test-Path $CoreDllDir) {
    $coreDll = Join-Path $CoreDllDir "WeijingControl.Core.dll"
    if (Test-Path $coreDll) {
        Copy-Item $coreDll $InstallDir -Force
        Write-Log "Core DLL 复制完成" "OK"
    }
}

# =============================================================================
# 步骤 5：创建配置文件
# =============================================================================
Write-Log "正在生成配置文件..." "INFO"

$appsettings = @{
    "ConnectionStrings" = @{
        "Sqlite" = "Data Source=$dataDir\weijing.db"
    }
    "InfluxDB" = @{
        "Url" = "http://localhost:8086"
        "Token" = "weijing-token"
        "Bucket" = "weijing"
        "Org" = "weijing"
    }
    "Mqtt" = @{
        "Broker" = "localhost"
        "Port" = 1883
        "ClientId" = "weijing-api"
    }
    "Jwt" = @{
        "SecretKey" = "WeijingControl2024SecureKeyForJwtTokenGeneration!"
        "Issuer" = "WeijingControl"
        "Audience" = "WeijingControl"
        "ExpireHours" = 24
    }
    "Serilog" = @{
        "MinimumLevel" = "Information"
        "WriteTo" = @(
            @{ "Name" = "Console" }
            @{ "Name" = "File"; "Args" = @{ "path" = "$logDir\api-.log"; "rollingInterval" = "Day" } }
        )
    }
}

$appsettingsPath = Join-Path $InstallDir "appsettings.Production.json"
$appsettings | ConvertTo-Json -Depth 10 | Out-File -FilePath $appsettingsPath -Encoding UTF8
Write-Log "配置文件生成完成: $appsettingsPath" "OK"

# =============================================================================
# 步骤 6：注册 Windows 服务
# =============================================================================
Write-Log "正在注册 Windows 服务: $ServiceName" "INFO"

# 检查服务是否已存在
$existingService = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($existingService) {
    Write-Log "服务 $ServiceName 已存在，正在停止并删除..." "WARN"
    Stop-Service -Name $ServiceName -Force -ErrorAction SilentlyContinue
    sc.exe delete $ServiceName | Out-Null
    Start-Sleep -Seconds 2
}

# 注册服务
$exePath = Join-Path $InstallDir "WeijingControl.Api.exe"
if (-not (Test-Path $exePath)) {
    $exePath = Join-Path $InstallDir "WeijingControl.Api.dll"
    # 如果只有 DLL，使用 dotnet 作为服务宿主
    sc.exe create $ServiceName binPath= "dotnet `"$exePath`"" start= auto DisplayName= "蔚境智控 API 服务" | Out-Null
} else {
    sc.exe create $ServiceName binPath= $exePath start= auto DisplayName= "蔚境智控 API 服务" | Out-Null
}

if ($LASTEXITCODE -ne 0) {
    Write-Log "服务注册失败！" "ERROR"
    exit 1
}

# 配置服务恢复策略
sc.exe failure $ServiceName reset= 86400 actions= restart/5000/restart/10000/restart/30000 | Out-Null

# 设置服务描述
sc.exe description $ServiceName "蔚境智控 v3 商用版 API 服务 — KNX 智能控制中间件" | Out-Null

Write-Log "Windows 服务注册完成" "OK"

# =============================================================================
# 步骤 7：配置防火墙规则
# =============================================================================
Write-Log "正在配置防火墙规则（端口 $Port）..." "INFO"

$firewallRuleName = "WeijingControl API ($Port)"
$existingRule = Get-NetFirewallRule -DisplayName $firewallRuleName -ErrorAction SilentlyContinue
if ($existingRule) {
    Remove-NetFirewallRule -DisplayName $firewallRuleName
}

New-NetFirewallRule -DisplayName $firewallRuleName `
    -Direction Inbound `
    -Protocol TCP `
    -LocalPort $Port `
    -Action Allow `
    -Profile Any `
    -Description "蔚境智控 API 服务入站规则" | Out-Null

Write-Log "防火墙规则配置完成" "OK"

# =============================================================================
# 步骤 8：启动服务
# =============================================================================
Write-Log "正在启动服务: $ServiceName" "INFO"
Start-Service -Name $ServiceName
Start-Sleep -Seconds 3

$serviceStatus = Get-Service -Name $ServiceName
if ($serviceStatus.Status -eq "Running") {
    Write-Log "服务启动成功！状态: Running" "OK"
} else {
    Write-Log "服务启动失败！状态: $($serviceStatus.Status)" "ERROR"
    Write-Log "请查看事件日志或 $logDir\api-.log 获取详细信息" "WARN"
    exit 1
}

# =============================================================================
# 步骤 9：验证服务
# =============================================================================
Write-Log "正在验证服务可用性..." "INFO"
Start-Sleep -Seconds 5

try {
    $response = Invoke-WebRequest -Uri "http://localhost:$Port/health" -UseBasicParsing -TimeoutSec 10
    if ($response.StatusCode -eq 200) {
        Write-Log "服务健康检查通过！" "OK"
    }
} catch {
    Write-Log "健康检查未通过（服务可能仍在初始化，请稍后重试）" "WARN"
}

# =============================================================================
# 安装完成总结
# =============================================================================
Write-Log ""
Write-Log "========================================" "INFO"
Write-Log "  蔚境智控 v3 安装完成！" "OK"
Write-Log "========================================" "INFO"
Write-Log ""
Write-Log "安装目录:    $InstallDir"
Write-Log "数据目录:    $dataDir"
Write-Log "日志目录:    $logDir"
Write-Log "服务名称:    $ServiceName"
Write-Log "API 地址:    http://localhost:$Port"
Write-Log "Swagger:     http://localhost:$Port/swagger"
Write-Log "默认账户:    admin / admin123"
Write-Log ""
Write-Log "管理命令:"
Write-Log "  启动服务:   Start-Service -Name '$ServiceName'"
Write-Log "  停止服务:   Stop-Service -Name '$ServiceName'"
Write-Log "  重启服务:   Restart-Service -Name '$ServiceName'"
Write-Log "  查看状态:   Get-Service -Name '$ServiceName'"
Write-Log ""
Write-Log "请首次登录后立即修改默认密码！" "WARN"
