# Build script for Qihang Startup Manager (net48, C# 5 via csc.exe)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root 'src'
$ui = Join-Path $root 'ui'
$assets = Join-Path $root 'assets'
$dist = Join-Path $root 'dist'
$pkg = Join-Path $root 'vendor\webview2\pkg'

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found: $csc" }

$coreDll = Join-Path $pkg 'lib\net462\Microsoft.Web.WebView2.Core.dll'
$winformsDll = Join-Path $pkg 'lib\net462\Microsoft.Web.WebView2.WinForms.dll'
$loaderDll = Join-Path $pkg 'runtimes\win-x64\native\WebView2Loader.dll'
foreach ($f in @($coreDll, $winformsDll, $loaderDll)) {
    if (-not (Test-Path $f)) { throw "Missing dependency: $f" }
}

if (Test-Path $dist) { Remove-Item -Recurse -Force $dist }
New-Item -ItemType Directory -Path $dist | Out-Null
New-Item -ItemType Directory -Path (Join-Path $dist 'ui') | Out-Null

$sources = @(Get-ChildItem -Path $src -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
$rsp = Join-Path $root 'build.rsp'
$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('/nologo')
$lines.Add('/target:winexe')
$lines.Add('/platform:x64')
$lines.Add('/optimize+')
$lines.Add('/debug-')
$lines.Add('/codepage:65001')
$lines.Add('/utf8output')
$lines.Add('/warn:4')
$lines.Add('/out:"' + (Join-Path $dist 'QihangStartup.exe') + '"')
$icon = Join-Path $assets 'app.ico'
if (Test-Path $icon) { $lines.Add('/win32icon:"' + $icon + '"') }
$manifest = Join-Path $src 'app.manifest'
if (Test-Path $manifest) { $lines.Add('/win32manifest:"' + $manifest + '"') }
foreach ($r in @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.Management.dll','Microsoft.CSharp.dll')) {
    $lines.Add('/r:' + $r)
}
$lines.Add('/r:"' + $coreDll + '"')
$lines.Add('/r:"' + $winformsDll + '"')
foreach ($s in $sources) { $lines.Add('"' + $s + '"') }
[System.IO.File]::WriteAllLines($rsp, $lines, (New-Object System.Text.UTF8Encoding($false)))

Write-Host 'Compiling...'
& $csc "@$rsp"
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }

Copy-Item -Force $coreDll (Join-Path $dist 'Microsoft.Web.WebView2.Core.dll')
Copy-Item -Force $winformsDll (Join-Path $dist 'Microsoft.Web.WebView2.WinForms.dll')
Copy-Item -Force $loaderDll (Join-Path $dist 'WebView2Loader.dll')
if (Test-Path $icon) { Copy-Item -Force $icon (Join-Path $dist 'app.ico') }

if (Test-Path $ui) { Copy-Item -Recurse -Force (Join-Path $ui '*') (Join-Path $dist 'ui') }
$help = Join-Path $root '使用说明.html'
if (Test-Path $help) { Copy-Item -Force $help (Join-Path $dist '使用说明.html') }

Remove-Item -Force $rsp -ErrorAction SilentlyContinue
Write-Host "Build OK: $(Join-Path $dist 'QihangStartup.exe')"
Get-ChildItem $dist | Select-Object Name, Length | Format-Table -AutoSize
