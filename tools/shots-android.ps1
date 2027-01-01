param(
  [string]$ApkPath = "apk\app-debug.apk",
  [string]$OutDir = "."
)

$ErrorActionPreference = "Stop"

# --- locate adb -------------------------------------------------------------
$candidates = @(
  "$env:ANDROID_HOME\platform-tools\adb.exe",
  "$env:ANDROID_SDK_ROOT\platform-tools\adb.exe",
  "C:\Android\android-sdk\platform-tools\adb.exe",
  "C:\Android\Sdk\platform-tools\adb.exe",
  "C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe",
  "$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe"
)
$adb = $null
foreach ($c in $candidates) {
  if ($c -and (Test-Path -LiteralPath $c)) { $adb = $c; break }
}
if (-not $adb) {
  $cmd = Get-Command adb -ErrorAction SilentlyContinue
  if ($cmd) { $adb = $cmd.Source }
}
if (-not $adb) { throw "adb not found" }
Write-Host "adb = $adb"
& $adb wait-for-device

# --- install ----------------------------------------------------------------
Write-Host "installing $ApkPath"
& $adb install -r $ApkPath
if ($LASTEXITCODE -ne 0) { throw "adb install failed with $LASTEXITCODE" }

$pkgs = & $adb shell pm list packages
$pkg = ($pkgs | Select-String -Pattern "localsend" -CaseSensitive:$false | Select-Object -First 1)
if (-not $pkg) { throw "package not found in: $pkgs" }
$pkgName = ($pkg.Line -replace "^package:", "").Trim()
Write-Host "package = $pkgName"

# --- screen size ------------------------------------------------------------
$sizeLine = (& $adb shell wm size | Select-String -Pattern "(\d+)x(\d+)").Matches[0].Value
$wh = $sizeLine -split "x"
$W = [int]$wh[0]
$H = [int]$wh[1]
Write-Host "screen = ${W}x${H}"

function Snap([string]$name) {
  $remote = "/sdcard/$name.png"
  & $adb shell screencap -p $remote | Out-Null
  $local = Join-Path $OutDir "$name.png"
  & $adb pull $remote $local | Out-Null
  if (-not (Test-Path -LiteralPath $local)) { throw "pull failed: $name" }
  Write-Host "captured $local ($((Get-Item -LiteralPath $local).Length) bytes)"
}

function Tap([int]$x, [int]$y) {
  & $adb shell input tap $x $y | Out-Null
}

# --- launch ----------------------------------------------------------------
& $adb shell monkey -p $pkgName -c android.intent.category.LAUNCHER 1 | Out-Null
Start-Sleep -Seconds 30

$y = [int]($H - $H * 7 / 100)
$x1 = [int]($W / 6)
$x2 = [int]($W / 2)
$x3 = [int]($W * 5 / 6)
Write-Host "tabs at y=$y x=$x1/$x2/$x3"

Tap $x1 $y
Start-Sleep -Seconds 4
Snap "android-receive"

Tap $x2 $y
Start-Sleep -Seconds 5
Snap "android-send"

Tap $x3 $y
Start-Sleep -Seconds 5
Snap "android-settings"

& $adb shell rm -f /sdcard/android-receive.png /sdcard/android-send.png /sdcard/android-settings.png | Out-Null
Write-Host "done"
