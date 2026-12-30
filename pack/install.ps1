# 启航 · 开机自启管家 - 安装脚本
# 用法：双击「安装启航.cmd」，或在 PowerShell 中运行本脚本。
param(
    [switch]$NoPause
)

$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

function Test-IsAdmin {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

# 关闭正在运行的旧版本、写入受保护位置都需要管理员权限；非管理员时自动请求提权
if (-not (Test-IsAdmin)) {
    try {
        $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $PSCommandPath + '"'))
        Start-Process -FilePath 'powershell.exe' -Verb RunAs -ArgumentList $argList -Wait | Out-Null
        exit 0
    } catch {
        Write-Host ''
        Write-Host '  × 安装需要管理员权限：请在弹出的“用户账户控制”窗口点“是”。' -ForegroundColor Red
        if (-not $NoPause) { Read-Host '按回车键关闭窗口' | Out-Null }
        exit 1
    }
}

$AppName = '启航 · 开机自启管家'
$ExeName = 'QihangStartup.exe'
$InstallDir = Join-Path $env:LOCALAPPDATA 'Programs\QihangStartup'
$DataDir = Join-Path $env:LOCALAPPDATA 'QihangStartup'
$Desktop = [Environment]::GetFolderPath('Desktop')
$Programs = [Environment]::GetFolderPath('Programs')
$StartMenuDir = Join-Path $Programs '启航开机自启管家'
$DesktopLnk = Join-Path $Desktop '启航 · 开机自启管家.lnk'
$StartLnk = Join-Path $StartMenuDir '启航 · 开机自启管家.lnk'
$UninstallLnk = Join-Path $StartMenuDir '卸载启航.lnk'
$WebView2Url = 'https://developer.microsoft.com/zh-cn/microsoft-edge/webview2/'
$Payload = @(
    'QihangStartup.exe',
    'Microsoft.Web.WebView2.Core.dll',
    'Microsoft.Web.WebView2.WinForms.dll',
    'WebView2Loader.dll',
    'app.ico',
    '使用说明.html',
    'uninstall.ps1',
    'uninstall.cmd'
)

function Pause-End([int]$Code) {
    if (-not $NoPause) {
        Write-Host ''
        Read-Host '按回车键关闭窗口' | Out-Null
    }
    exit $Code
}

function Write-Step([string]$Text) { Write-Host ("  · " + $Text) -ForegroundColor DarkGray }
function Write-Ok([string]$Text) { Write-Host ("  √ " + $Text) -ForegroundColor Green }

function New-Shortcut([string]$Path, [string]$Target, [string]$Arguments, [string]$WorkDir, [string]$Icon, [string]$Desc) {
    $shell = New-Object -ComObject WScript.Shell
    $lnk = $shell.CreateShortcut($Path)
    $lnk.TargetPath = $Target
    if ($Arguments) { $lnk.Arguments = $Arguments }
    $lnk.WorkingDirectory = $WorkDir
    if ($Icon) { $lnk.IconLocation = $Icon }
    $lnk.Description = $Desc
    $lnk.Save()
}

function Test-WebView2Runtime {
    $keys = @(
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}',
        'HKLM:\SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}',
        'HKCU:\SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}'
    )
    foreach ($k in $keys) {
        try {
            $pv = (Get-ItemProperty -LiteralPath $k -Name 'pv' -ErrorAction Stop).pv
            if ($pv -and $pv -ne '0.0.0.0') { return $true }
        } catch { }
    }
    return $false
}

try {
    Write-Host ''
    Write-Host ("  " + $AppName + " · 安装程序") -ForegroundColor White
    Write-Host '  ─────────────────────────────────────────' -ForegroundColor DarkGray

    # 1. 检查安装包完整性
    $missing = @()
    foreach ($name in $Payload) {
        if (-not (Test-Path -LiteralPath (Join-Path $PSScriptRoot $name))) { $missing += $name }
    }
    if (-not (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'ui\index.html'))) { $missing += 'ui\index.html' }
    if ($missing.Count -gt 0) {
        Write-Host ("  × 安装包不完整，缺少：" + ($missing -join '、')) -ForegroundColor Red
        Write-Host '    请确认压缩包已完整解压后，再运行安装脚本。' -ForegroundColor Yellow
        Pause-End 1
    }
    Write-Ok '安装包检查通过'

    # 2. WebView2 运行库检查（Win10/11 通常已随 Edge 安装）
    if (-not (Test-WebView2Runtime)) {
        Write-Host ''
        Write-Host '  ! 未检测到 Microsoft Edge WebView2 Runtime，界面需要它才能显示。' -ForegroundColor Yellow
        Write-Host ("    官方下载页：" + $WebView2Url)
        $answer = Read-Host '  是否现在自动下载并安装 WebView2 Runtime？(Y/N)'
        if ($answer -match '^[Yy]') {
            $setup = Join-Path $env:TEMP 'MicrosoftEdgeWebview2Setup.exe'
            Write-Step '正在下载 WebView2 启动器…'
            try {
                [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
                Invoke-WebRequest -Uri 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $setup -UseBasicParsing
                Write-Step '正在安装 WebView2 Runtime（如弹出权限窗口请点“是”）…'
                Start-Process -FilePath $setup -ArgumentList '/silent /install' -Wait
                Remove-Item -LiteralPath $setup -Force -ErrorAction SilentlyContinue
            } catch {
                Write-Host ("  × 自动安装失败：" + $_.Exception.Message) -ForegroundColor Red
                Write-Host '    请打开上面的官方下载页手动安装“常青版引导程序”，完成后再运行本安装脚本。' -ForegroundColor Yellow
                Pause-End 1
            }
            if (-not (Test-WebView2Runtime)) {
                Write-Host '  × 仍未检测到 WebView2 Runtime。请手动安装后重试。' -ForegroundColor Red
                Pause-End 1
            }
            Write-Ok 'WebView2 Runtime 已安装'
        } else {
            Write-Host '  已取消安装。请先安装 WebView2 Runtime，再重新运行本脚本。' -ForegroundColor Yellow
            Pause-End 1
        }
    } else {
        Write-Ok 'WebView2 运行库已就绪'
    }

    # 3. 关闭正在运行的旧版本，避免文件占用
    $running = Get-Process -Name 'QihangStartup' -ErrorAction SilentlyContinue
    if ($running) {
        Write-Step '检测到启航正在运行，正在关闭旧窗口以便更新…'
        foreach ($p in $running) { try { [void]$p.CloseMainWindow() } catch { } }
        Start-Sleep -Milliseconds 700
        $left = Get-Process -Name 'QihangStartup' -ErrorAction SilentlyContinue
        if ($left) {
            foreach ($p in $left) { try { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue } catch { } }
            Start-Sleep -Milliseconds 400
        }
        Write-Ok '旧窗口已关闭'
    }

    # 4. 复制程序文件
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
    $uiDir = Join-Path $InstallDir 'ui'
    New-Item -ItemType Directory -Path $uiDir -Force | Out-Null
    foreach ($name in $Payload) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination (Join-Path $InstallDir $name) -Force
    }
    Copy-Item -Path (Join-Path $PSScriptRoot 'ui\*') -Destination $uiDir -Recurse -Force
    Write-Ok ("程序文件已安装到：" + $InstallDir)

    # 5. 桌面快捷方式
    New-Item -ItemType Directory -Path $Desktop -Force | Out-Null
    New-Shortcut -Path $DesktopLnk -Target (Join-Path $InstallDir 'QihangStartup.exe') -Arguments '' -WorkDir $InstallDir -Icon ((Join-Path $InstallDir 'app.ico') + ',0') -Desc '启航 · 查看并管理开机自启项'
    Write-Ok '已创建桌面快捷方式「启航 · 开机自启管家」'

    # 6. 开始菜单快捷方式（启动 + 卸载）
    New-Item -ItemType Directory -Path $StartMenuDir -Force | Out-Null
    New-Shortcut -Path $StartLnk -Target (Join-Path $InstallDir 'QihangStartup.exe') -Arguments '' -WorkDir $InstallDir -Icon ((Join-Path $InstallDir 'app.ico') + ',0') -Desc '启航 · 查看并管理开机自启项'
    $psExe = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $unArgs = '-NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $InstallDir 'uninstall.ps1') + '"'
    New-Shortcut -Path $UninstallLnk -Target $psExe -Arguments $unArgs -WorkDir $InstallDir -Icon ((Join-Path $InstallDir 'app.ico') + ',0') -Desc '卸载启航 · 开机自启管家'
    Write-Ok '已创建开始菜单快捷方式'

    Write-Host ''
    Write-Host '  安装完成！' -ForegroundColor Green
    Write-Host ''
    Write-Host '  下一步：双击桌面的「启航 · 开机自启管家」启动。' -ForegroundColor White
    Write-Host '  首次启动会弹出「用户账户控制」，请点“是”。' -ForegroundColor White
    Write-Host '  使用前建议先看一看同目录下的「使用说明.html」。' -ForegroundColor DarkGray
    Write-Host ''
    Write-Host ("  数据目录：" + $DataDir + "（操作记录与开关原始状态）") -ForegroundColor DarkGray
    Write-Host ("  卸载入口：开始菜单 → 启航开机自启管家 → 卸载启航") -ForegroundColor DarkGray
    Pause-End 0
} catch {
    Write-Host ''
    Write-Host ("  × 安装失败：" + $_.Exception.Message) -ForegroundColor Red
    Write-Host '    常见原因：程序文件被占用、磁盘空间不足、无写入权限。' -ForegroundColor Yellow
    Write-Host '    请关闭启航窗口后重试；若仍失败，请把上面的错误信息反馈给维护者。' -ForegroundColor Yellow
    Pause-End 1
}
