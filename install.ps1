param(
  [switch]$NoAutoStart
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$exe = Join-Path $root 'MuseWallpaper.exe'
$ico = Join-Path $root 'MuseWall.ico'

if (-not (Test-Path -LiteralPath $exe)) {
  Write-Host '未找到 MuseWallpaper.exe，正在从源码编译...'
  & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'build.ps1')
  if ($LASTEXITCODE -ne 0) { throw '编译失败' }
}

# Create Desktop shortcut
$lnkPath = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Muse 壁纸伴侣.lnk'
$ws = New-Object -ComObject WScript.Shell
$sc = $ws.CreateShortcut($lnkPath)
$sc.TargetPath = $exe
$sc.WorkingDirectory = $root
if (Test-Path -LiteralPath $ico) { $sc.IconLocation = "$ico,0" }
$sc.Description = 'Muse 桌面端 Wallpaper Engine 壁纸伴侣'
$sc.Save()
Write-Host "[OK] 已创建桌面快捷方式: $lnkPath"

# Register silent login autostart
if (-not $NoAutoStart) {
  Set-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'MuseWallpaper' -Value "`"$exe`" --silent"
  Write-Host '[OK] 已启用开机静默驻留自启（无窗口、无系统托盘图标）'
}

# Start silently right away
if (-not (Get-Process -Name 'MuseWallpaper' -ErrorAction SilentlyContinue)) {
  Start-Process -FilePath $exe -ArgumentList '--silent' -WorkingDirectory $root | Out-Null
  Write-Host '[OK] 已在后台静默启动。打开 Muse 即可在右下角看到可拖动的 Q 版挂件。'
} else {
  Write-Host '[OK] MuseWallpaper 已在运行中。'
}
