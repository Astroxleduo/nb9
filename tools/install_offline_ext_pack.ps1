param(
    [string]$Zip = (Join-Path $PSScriptRoot "..\UnityVR\Build\Android\NB9-OfflineExtended-v0.13.zip"),
    [string]$Adb = "E:\Rea\tools\platform-tools\adb.exe",
    [string]$Package = "com.DefaultCompany.qmyyz",
    [string]$Serial = "",
    [switch]$Uninstall
)

# R93 可选离线扩展包安装脚本：把解压后的 nb9/extended 推到 PICO 的
# /sdcard/Android/data/<包名>/files/offline_ext/nb9/extended 下，
# 应用在离线时优先从 persistentDataPath/offline_ext/nb9 读取扩展索引与模型。
$ErrorActionPreference = "Stop"

if (-not (Test-Path -LiteralPath $Adb)) {
    $cmd = Get-Command adb -ErrorAction SilentlyContinue
    if ($cmd) { $Adb = $cmd.Source } else { throw "找不到 adb：$Adb（可用 -Adb 指定路径）" }
}

$devices = & $Adb devices | Select-Object -Skip 1 | Where-Object { $_ -match "\tdevice$" }
if (-not $devices) { throw "未检测到在线设备，请先唤醒并连接 PICO（adb devices 为空）" }
if (-not $Serial) {
    if ($devices.Count -gt 1) { throw "检测到多台设备，请用 -Serial 指定目标设备" }
    $Serial = ($devices[0] -split "\t")[0]
}

$targetRoot = "/sdcard/Android/data/$Package/files/offline_ext"
$extFile = "$targetRoot/nb9/extended/exhibits_extended.json"

if ($Uninstall) {
    & $Adb -s $Serial shell rm -rf "$targetRoot/nb9/extended"
    Write-Host "已移除设备离线扩展包（$targetRoot/nb9/extended）"
    exit 0
}

if (-not (Test-Path -LiteralPath $Zip)) { throw "找不到离线扩展包：$Zip" }
$tmp = Join-Path $env:TEMP ("nb9_offline_ext_" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $tmp | Out-Null
try {
    Write-Host "解压离线扩展包：$Zip"
    Expand-Archive -LiteralPath $Zip -DestinationPath $tmp -Force
    if (-not (Test-Path -LiteralPath (Join-Path $tmp "nb9\extended\exhibits_extended.json"))) {
        throw "离线扩展包结构异常：缺少 nb9\extended\exhibits_extended.json"
    }
    & $Adb -s $Serial shell mkdir -p "$targetRoot"
    Write-Host "推送 nb9/extended 到设备 $Serial …"
    & $Adb -s $Serial push (Join-Path $tmp "nb9") "$targetRoot/"
    if ($LASTEXITCODE -ne 0) { throw "adb push 失败（exit=$LASTEXITCODE）" }
    $check = & $Adb -s $Serial shell ls "$extFile" 2>&1
    if ($LASTEXITCODE -ne 0 -or $check -notmatch "exhibits_extended\.json") { throw "推送后未找到 $extFile" }
    Write-Host "安装完成：$extFile"
    Write-Host "重新启动 NB9 VR 应用后，断网时即可在特别展加载 69 件扩展展品。"
} finally {
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
