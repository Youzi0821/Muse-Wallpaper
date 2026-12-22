$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fw="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
if(-not (Test-Path -LiteralPath "$PSScriptRoot\MuseWall.ico")){
 & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\icon.ps1"
}
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:MuseWall.ico /out:MuseWallpaper.exe /resource:Panel.xaml,Panel.xaml /resource:Quotes.xaml,Quotes.xaml /resource:assets\chibi.png,chibi.png "/reference:$fw\WPF\WindowsBase.dll" /reference:System.Xaml.dll /reference:System.Web.Extensions.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "/reference:$fw\WPF\PresentationCore.dll" "/reference:$fw\WPF\PresentationFramework.dll" Main.cs InputGlow.cs SidebarGlow.cs GlowColors.cs Glass.cs Panel.cs GalleryMotion.cs Library.cs WindowLink.cs Underlay.cs Ink.cs DesktopExtension.cs Quotes.cs QuoteBubble.cs Mascot.cs HeadPat.cs Pose.cs WallOptions.cs VideoStage.cs
if($LASTEXITCODE){throw 'Build failed'}
$test=Start-Process -FilePath "$PSScriptRoot\MuseWallpaper.exe" -ArgumentList '--test','--pixels' -WindowStyle Hidden -Wait -PassThru
Get-Content -LiteralPath "$PSScriptRoot\checks.txt" -Encoding UTF8
if($test.ExitCode){throw 'Checks failed'}
