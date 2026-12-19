$ErrorActionPreference = 'SilentlyContinue'

# Stop running companion
$mp = Get-Process -Name 'MuseWallpaper'
if ($mp) {
  $null = taskkill.exe /f /im MuseWallpaper.exe /t 2>&1
  Start-Sleep -Milliseconds 400
}

# Remove autostart registry entry
Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'MuseWallpaper'
Write-Host '[OK] 已移除开机自启项'

# Remove Desktop shortcut
$lnkPath = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Muse 壁纸伴侣.lnk'
if (Test-Path -LiteralPath $lnkPath) {
  Remove-Item -LiteralPath $lnkPath -Force
  Write-Host "[OK] 已删除桌面快捷方式: $lnkPath"
}

# Remove local config folders
foreach ($d in @((Join-Path $env:USERPROFILE '.muse-wallpaper'), (Join-Path $env:LOCALAPPDATA 'MuseWallpaper'))) {
  if (Test-Path -LiteralPath $d) {
    Remove-Item -LiteralPath $d -Recurse -Force
    Write-Host "[OK] 已清理配置目录: $d"
  }
}

Write-Host '[DONE] 卸载完成。如需彻底删除程序文件，可直接移除当前目录；若 Muse 窗口仍保持半透明，退出并重开 Muse 即可恢复。'
