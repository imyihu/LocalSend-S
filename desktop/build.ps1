param(
    [string]$Out = ''
)
$ErrorActionPreference = 'Stop'
$root = 'C:\Users\isiyu\Doubao\chats\2026-12-29\new-chat\LocalSend-apple'
$src  = Join-Path $root 'src'
$b    = Join-Path $root 'build'
$csc  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$wpf  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF'
$fx   = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
if (-not $Out) { $Out = Join-Path $root 'LocalSend S.exe' }

$refs = @(
    "/r:$wpf\PresentationFramework.dll",
    "/r:$wpf\PresentationCore.dll",
    "/r:$wpf\WindowsBase.dll",
    "/r:$fx\System.Xaml.dll",
    "/r:$fx\System.dll",
    "/r:$fx\System.Core.dll",
    "/r:$fx\System.xml.dll",
    "/r:$fx\System.Windows.Forms.dll",
    "/r:$fx\System.Drawing.dll",
    "/r:$fx\System.IO.Compression.dll",
    "/r:$fx\System.IO.Compression.FileSystem.dll"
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
    "$src\Diag.cs" "$src\Proto.cs" "$src\Net.cs" "$src\Core.cs" "$src\Updater.cs" "$src\Ui.cs"

if ($LASTEXITCODE -eq 0) { "BUILD OK -> $Out" } else { "BUILD FAILED $LASTEXITCODE" }

