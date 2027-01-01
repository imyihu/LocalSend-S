param(
    [string]$Out = ''
)
$ErrorActionPreference = 'Stop'
# 同时兼容两种目录布局：源码在 src\（本地开发）或与 build.ps1 同级（本仓库 desktop\）
$root = Split-Path -Parent $PSScriptRoot
$src  = Join-Path $root 'src'
if (-not (Test-Path $src)) { $root = $PSScriptRoot; $src = $PSScriptRoot }
$b    = Join-Path $root 'build'
$csc  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$wpf  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF'
$fx   = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
if (-not $Out) { $Out = Join-Path $root 'LocalSend 简约版.exe' }

$refs = @(
    "/r:$wpf\PresentationFramework.dll",
    "/r:$wpf\PresentationCore.dll",
    "/r:$wpf\WindowsBase.dll",
    "/r:$fx\System.Xaml.dll",
    "/r:$fx\System.dll",
    "/r:$fx\System.Core.dll",
    "/r:$fx\System.Xml.dll",
    "/r:$fx\System.Windows.Forms.dll",
    "/r:$fx\System.Drawing.dll"
)

& $csc /nologo /target:winexe /platform:anycpu /optimize+ /out:$Out `
    /win32icon:"$b\localsend.ico" /win32manifest:"$src\app.manifest" `
    "/resource:$src\ui.xaml,ui.xaml" `
    "/resource:$b\logo.png,logo.png" `
    "/resource:$b\localsend.ico,app.ico" `
    "/resource:$b\tray.ico,tray.ico" `
    "/resource:$b\ls.pfx,ls.pfx" `
    "/resource:$b\tray.wav,tray.wav" `
    @refs `
    "$src\Diag.cs" "$src\Proto.cs" "$src\Net.cs" "$src\Core.cs" "$src\Ui.cs"

if ($LASTEXITCODE -eq 0) { "BUILD OK -> $Out" } else { "BUILD FAILED $LASTEXITCODE" }

