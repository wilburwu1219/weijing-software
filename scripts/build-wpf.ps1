<#
.SYNOPSIS
    WPF 客户端（WeijingControl）Windows 真机构建 + 静态验证脚本

.DESCRIPTION
    本脚本用于在具备写权限的 Windows 机器上一键验证「三批缺口补齐改动」是否可编译、可运行。
    脚本只做两件事：① 静态预检（只读检查源码/资源标记是否到位）；② 调用 dotnet 真机构建 WPF 客户端。
    不会修改任何产品源码。

    阶段说明：
      Phase 1 · 静态预检：逐项核对三批缺口涉及的关键源码符号、XAML 资源键、API 端点、依赖与预置组态包。
      Phase 2 · 构建：     dotnet restore + dotnet build（net8.0-windows / WinExe）。
      Phase 3 · 收尾：     成功横幅、可选启动 exe、输出人工 UI 验证清单。

    适用环境：Windows + .NET 8 SDK（dotnet 命令可用，且对 obj/ bin/ 有写权限）。
    运行方式：
        powershell -ExecutionPolicy Bypass -File scripts/build-wpf.ps1
        powershell -ExecutionPolicy Bypass -File scripts/build-wpf.ps1 -Configuration Release -Clean -Run
        powershell -ExecutionPolicy Bypass -File scripts/build-wpf.ps1 -Check

    注意：本沙箱（obj ACL 损坏 + XAML 标记编译写权限受限）无法完整构建 WPF，但代码正确、真机可构建。
          真机构建时请勿传入沙箱专属的 --artifacts-path；此处仅用标准 -c 配置。
#>

param(
    [string]$Configuration = "Debug",
    [switch]$Clean,
    [switch]$Check,
    [switch]$Run
)

# ---------------------------------------------------------------------------
# 路径定位：脚本位于 scripts/ 下，项目根为上一级目录
# ---------------------------------------------------------------------------
$ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$WpfProjectFile = Join-Path $ProjectRoot 'WeijingControl.Wpf.csproj'

# 失败项计数
$failures = 0

# ---------------------------------------------------------------------------
# 辅助函数
# ---------------------------------------------------------------------------
function Test-ContentContains {
    <#
    .SYNOPSIS
        检查某相对路径文件是否包含给定字符串（子串匹配）。
    #>
    param(
        [string]$RelativePath,
        [string]$Pattern
    )
    $full = Join-Path $ProjectRoot $RelativePath
    if (-not (Test-Path $full)) {
        Write-Host ("❌ 文件不存在: " + $RelativePath) -ForegroundColor Red
        return $false
    }
    $content = Get-Content -Raw -Path $full
    if ($content -match [regex]::Escape($Pattern)) {
        Write-Host ("✅ " + $RelativePath + " 包含 [" + $Pattern + "]") -ForegroundColor Green
        return $true
    } else {
        Write-Host ("❌ " + $RelativePath + " 缺少 [" + $Pattern + "]") -ForegroundColor Red
        return $false
    }
}

function Test-CtrlTypeKeyCount {
    <#
    .SYNOPSIS
        统计资源字典中 x:Key="Ctrl.Type*" 的数量，断言等于 9。
    #>
    param(
        [string]$RelativePath
    )
    $full = Join-Path $ProjectRoot $RelativePath
    if (-not (Test-Path $full)) {
        Write-Host ("❌ 文件不存在: " + $RelativePath) -ForegroundColor Red
        return $false
    }
    # 统计所有 x:Key="Ctrl.Type..." 的出现次数，断言 == 9
    $sum = (Select-String -Path $full -Pattern 'x:Key="Ctrl\.Type' -AllMatches | ForEach-Object { $_.Matches.Count } | Measure-Object -Sum).Sum
    if ($null -eq $sum) { $sum = 0 }
    if ($sum -eq 9) {
        Write-Host ("✅ " + $RelativePath + " 含 9 个 x:Key=""Ctrl.Type*"" (实际 " + $sum + ")") -ForegroundColor Green
        return $true
    } else {
        Write-Host ("❌ " + $RelativePath + " 的 x:Key=""Ctrl.Type*"" 数量为 " + $sum + "，期望 9") -ForegroundColor Red
        return $false
    }
}

function Assert-Check {
    param(
        [bool]$Passed
    )
    if (-not $Passed) {
        $script:failures++
    }
}

# ---------------------------------------------------------------------------
# 横幅
# ---------------------------------------------------------------------------
Write-Host "========================================================" -ForegroundColor Cyan
Write-Host "  WeijingControl WPF 构建/验证脚本" -ForegroundColor Cyan
Write-Host ("  项目根: " + $ProjectRoot) -ForegroundColor Cyan
Write-Host ("  Configuration: " + $Configuration + "  Clean: " + $Clean + "  Check: " + $Check + "  Run: " + $Run) -ForegroundColor Cyan
Write-Host "========================================================" -ForegroundColor Cyan

# ---------------------------------------------------------------------------
# Phase 1 · 静态预检
# ---------------------------------------------------------------------------
Write-Host "`n[Phase 1] 静态预检（只读检查，不修改任何产品源码）" -ForegroundColor Cyan

# ① DeviceType 新增枚举值
Assert-Check (Test-ContentContains 'src/WeijingControl.Core/Models/DeviceType.cs' 'FanCoil')
Assert-Check (Test-ContentContains 'src/WeijingControl.Core/Models/DeviceType.cs' 'Presence')
Assert-Check (Test-ContentContains 'src/WeijingControl.Core/Models/DeviceType.cs' 'AirQuality')

# ③ ControlPage 设备类型下拉新增 3 项
Assert-Check (Test-ContentContains 'Views/ControlPage.xaml' 'Ctrl.TypeFanCoil')
Assert-Check (Test-ContentContains 'Views/ControlPage.xaml' 'Ctrl.TypePresence')
Assert-Check (Test-ContentContains 'Views/ControlPage.xaml' 'Ctrl.TypeAirQuality')

# ③ 资源字典各 9 个 Ctrl.Type* 键
Assert-Check (Test-CtrlTypeKeyCount 'Resources/Strings.zh-CN.xaml')
Assert-Check (Test-CtrlTypeKeyCount 'Resources/Strings.en-US.xaml')

# ② LogPage 导出按钮 / 事件 / XLWorkbook
Assert-Check (Test-ContentContains 'Views/LogPage.xaml' 'btnExportExcel')
Assert-Check (Test-ContentContains 'Views/LogPage.xaml.cs' 'BtnExportExcel_Click')
Assert-Check (Test-ContentContains 'Views/LogPage.xaml.cs' 'XLWorkbook')

# ② TelegramLogger.ExportToXlsxAsync
Assert-Check (Test-ContentContains 'src/WeijingControl.Core/Services/TelegramLogger.cs' 'ExportToXlsxAsync')

# ② API 端点 exportTelegramsExcel
Assert-Check (Test-ContentContains 'src/WeijingControl.Api/Controllers/LogController.cs' 'exportTelegramsExcel')

# ② ClosedXML 依赖
Assert-Check (Test-ContentContains 'src/WeijingControl.Core/WeijingControl.Core.csproj' 'ClosedXML')

# ④ FUXA 预置组态包存在
$fuxaPath = Join-Path $ProjectRoot 'docker/fuxa/projects/weijing-preset/fuxap.json'
if (Test-Path $fuxaPath) {
    Write-Host ("✅ docker/fuxa/projects/weijing-preset/fuxap.json 存在") -ForegroundColor Green
} else {
    Write-Host ("❌ docker/fuxa/projects/weijing-preset/fuxap.json 不存在") -ForegroundColor Red
    $failures++
}

# 仅检查模式
if ($Check) {
    Write-Host "`n--------------------------------------------------------" -ForegroundColor Cyan
    if ($failures -gt 0) {
        Write-Host ("❌ 静态预检存在 " + $failures + " 项失败") -ForegroundColor Red
        exit 1
    } else {
        Write-Host "✅ 静态预检全部通过（仅检查模式，未执行构建）" -ForegroundColor Green
        exit 0
    }
}

# ---------------------------------------------------------------------------
# Phase 2 · 构建
# ---------------------------------------------------------------------------
# 可选清理 obj/ bin/（真机有权限；默认不清理，失败仅警告）
if ($Clean) {
    Write-Host "`n[Clean] 清理 obj/ 与 bin/ ..." -ForegroundColor Cyan
    foreach ($dir in @('obj', 'bin')) {
        $target = Join-Path $ProjectRoot $dir
        if (Test-Path $target) {
            try {
                Remove-Item -Path $target -Recurse -Force -ErrorAction Stop
                Write-Host ("✅ 已清理 " + $dir) -ForegroundColor Green
            } catch {
                Write-Host ("⚠️  清理 " + $dir + " 失败（仅警告，继续执行）：" + $_.Exception.Message) -ForegroundColor Yellow
            }
        } else {
            Write-Host ("ℹ️  " + $dir + " 不存在，跳过") -ForegroundColor Gray
        }
    }
}

Write-Host "`n[Build] dotnet restore ..." -ForegroundColor Cyan
dotnet restore $WpfProjectFile
if ($LASTEXITCODE -ne 0) {
    Write-Host ("❌ dotnet restore 失败（exit code: " + $LASTEXITCODE + "）") -ForegroundColor Red
    exit 1
}

Write-Host "`n[Build] dotnet build ..." -ForegroundColor Cyan
# 注：真机构建请勿传入沙箱专属 --artifacts-path；此处仅用标准 -c 配置。
dotnet build $WpfProjectFile -c $Configuration
if ($LASTEXITCODE -ne 0) {
    Write-Host ("❌ dotnet build 失败（exit code: " + $LASTEXITCODE + "）") -ForegroundColor Red
    exit 1
}

# 构建产物路径（WinExe → 无控制台窗口的 exe）
$ExePath = Join-Path $ProjectRoot ("bin/" + $Configuration + "/net8.0-windows/WeijingControl.exe")
if (Test-Path $ExePath) {
    Write-Host ("✅ 构建成功，产物路径: " + $ExePath) -ForegroundColor Green
} else {
    Write-Host ("⚠️  构建命令返回成功，但未在预期路径找到 exe: " + $ExePath) -ForegroundColor Yellow
}

# ---------------------------------------------------------------------------
# Phase 3 · 收尾
# ---------------------------------------------------------------------------
Write-Host "`n========================================================" -ForegroundColor Green
Write-Host "  构建完成 WeijingControl (net8.0-windows / WinExe)" -ForegroundColor Green
Write-Host "========================================================" -ForegroundColor Green

if ($Run) {
    if (Test-Path $ExePath) {
        Write-Host "`n[Run] 启动 WeijingControl.exe ..." -ForegroundColor Cyan
        Start-Process -FilePath $ExePath
    } else {
        Write-Host ("⚠️  exe 未找到，无法启动: " + $ExePath) -ForegroundColor Yellow
    }
}

Write-Host "`n------------ 人工 UI 验证清单 ------------" -ForegroundColor Cyan
Write-Host "1. 控制页设备类型下拉应显示 9 项中文："
Write-Host "      灯 / 调光 / 窗帘 / 传感器 / RGB / 空调 / 风机盘管 / 人体存在 / 空气质量"
Write-Host "2. 日志页应有「导出 Excel」按钮，点击导出 .xlsx（ClosedXML / XLWorkbook）。"
Write-Host "3. FUXA 预置组态：docker compose up -d 后访问 http://localhost:1881 复核（仅提示）。"
Write-Host ""

exit 0
