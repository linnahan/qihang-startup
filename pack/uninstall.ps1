# 启航 · 开机自启管家 - 卸载脚本
# 入口：开始菜单 → 启航开机自启管家 → 卸载启航；或安装目录里的「卸载启航.cmd」。
param(
    [switch]$NoPause,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

function Test-IsAdmin {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

# 关闭管理员权限的启航窗口、清理受保护目录需要管理员权限；非管理员时自动请求提权
if (-not (Test-IsAdmin)) {
    try {
        $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $PSCommandPath + '"'))
        Start-Process -FilePath 'powershell.exe' -Verb RunAs -ArgumentList $argList -Wait | Out-Null
        exit 0
    } catch {
        Write-Host ''
        Write-Host '  × 卸载需要管理员权限：请在弹出的“用户账户控制”窗口点“是”。' -ForegroundColor Red
        if (-not $NoPause) { Read-Host '按回车键关闭窗口' | Out-Null }
        exit 1
    }
}

$AppName = '启航 · 开机自启管家'
$InstallDir = Join-Path $env:LOCALAPPDATA 'Programs\QihangStartup'
$DataDir = Join-Path $env:LOCALAPPDATA 'QihangStartup'
$Desktop = [Environment]::GetFolderPath('Desktop')
$Programs = [Environment]::GetFolderPath('Programs')
$StartMenuDir = Join-Path $Programs '启航开机自启管家'
$DesktopLnk = Join-Path $Desktop '启航 · 开机自启管家.lnk'

function Pause-End([int]$Code) {
    if (-not $NoPause) {
        Write-Host ''
        Read-Host '按回车键关闭窗口' | Out-Null
    }
    exit $Code
}

try {
    Write-Host ''
    Write-Host ("  " + $AppName + " · 卸载程序") -ForegroundColor White
    Write-Host '  ─────────────────────────────────────────' -ForegroundColor DarkGray

    # 检查是否还有由本工具关闭的自启项，避免卸载后无法在界面里恢复
    $pending = 0
    $stateFile = Join-Path $DataDir 'state.json'
    if (Test-Path -LiteralPath $stateFile) {
        try {
            $raw = Get-Content -LiteralPath $stateFile -Raw -Encoding UTF8
            if ($raw) {
                $state = $raw | ConvertFrom-Json
                if ($state.ChangedItems) { $pending = @($state.ChangedItems.PSObject.Properties).Count }
            }
        } catch { $pending = 0 }
    }

    if ($pending -gt 0) {
        Write-Host ''
        Write-Host ("  ! 检测到还有 " + $pending + " 项开机自启处于本工具关闭状态。") -ForegroundColor Yellow
        Write-Host '    建议先打开「启航 · 开机自启管家」，把这些项目恢复为启用，再回来卸载。' -ForegroundColor Yellow
        Write-Host '    否则它们会继续保持关闭；卸载程序不会自动改动系统设置。' -ForegroundColor Yellow
        if (-not $Force) {
            $answer = Read-Host '  仍要继续卸载吗？(Y/N)'
            if ($answer -notmatch '^[Yy]') {
                Write-Host '  已取消卸载，程序和你的设置都没有改动。' -ForegroundColor DarkGray
                Pause-End 0
            }
        }
    } else {
        if (-not $Force) {
            $answer = Read-Host '  确定要卸载「启航 · 开机自启管家」吗？(Y/N)'
            if ($answer -notmatch '^[Yy]') {
                Write-Host '  已取消卸载，什么都没改动。' -ForegroundColor DarkGray
                Pause-End 0
            }
        }
    }

    # 关闭正在运行的启航
    $running = Get-Process -Name 'QihangStartup' -ErrorAction SilentlyContinue
    if ($running) {
        foreach ($p in $running) { try { [void]$p.CloseMainWindow() } catch { } }
        Start-Sleep -Milliseconds 700
        $left = Get-Process -Name 'QihangStartup' -ErrorAction SilentlyContinue
        if ($left) {
            foreach ($p in $left) { try { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue } catch { } }
            Start-Sleep -Milliseconds 300
        }
        Write-Host '  · 已关闭正在运行的启航' -ForegroundColor DarkGray
    }

    if (Test-Path -LiteralPath $DesktopLnk) {
        Remove-Item -LiteralPath $DesktopLnk -Force
        Write-Host '  √ 已移除桌面快捷方式' -ForegroundColor Green
    }
    if (Test-Path -LiteralPath $StartMenuDir) {
        Remove-Item -LiteralPath $StartMenuDir -Recurse -Force
        Write-Host '  √ 已移除开始菜单快捷方式' -ForegroundColor Green
    }

    Set-Location -LiteralPath $env:TEMP
    if (Test-Path -LiteralPath $InstallDir) {
        try {
            Remove-Item -LiteralPath $InstallDir -Recurse -Force -ErrorAction Stop
            Write-Host '  √ 已移除程序文件' -ForegroundColor Green
        } catch {
            # 极少数情况下脚本自身仍在占用安装目录，交由系统在 2 秒后清理
            $cmd = 'ping 127.0.0.1 -n 3 >nul & rmdir /s /q "' + $InstallDir + '"'
            Start-Process -FilePath (Join-Path $env:SystemRoot 'System32\cmd.exe') -ArgumentList '/c', $cmd -WindowStyle Hidden
            Write-Host '  √ 已安排清理程序文件（约 2 秒后完成）' -ForegroundColor Green
        }
    } else {
        Write-Host '  · 程序文件已不存在，跳过' -ForegroundColor DarkGray
    }

    Write-Host ''
    if (Test-Path -LiteralPath $DataDir) {
        Write-Host '  卸载完成。' -ForegroundColor Green
        Write-Host ("  操作记录与历史数据已保留在：" + $DataDir) -ForegroundColor DarkGray
        Write-Host '  如确认不再需要，可在确认没有“由本工具关闭”的自启项后，手动删除该文件夹。' -ForegroundColor DarkGray
        Write-Host '  删除数据只会清掉操作记录，不会改动任何系统自启设置。' -ForegroundColor DarkGray
    } else {
        Write-Host '  卸载完成。' -ForegroundColor Green
    }
    Pause-End 0
} catch {
    Write-Host ''
    Write-Host ("  × 卸载失败：" + $_.Exception.Message) -ForegroundColor Red
    Write-Host '    请先关闭所有启航窗口后重试；若仍失败，可手动删除桌面快捷方式、开始菜单里的“启航开机自启管家”以及安装目录。' -ForegroundColor Yellow
    Pause-End 1
}
