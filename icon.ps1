Add-Type -AssemblyName System.Drawing
$img=New-Object System.Drawing.Bitmap 192,192
$g=[Drawing.Graphics]::FromImage($img)
$g.SmoothingMode='AntiAlias'
$shape=New-Object Drawing.Drawing2D.GraphicsPath
$shape.AddArc(4,4,76,76,180,90);$shape.AddArc(112,4,76,76,270,90)
$shape.AddArc(112,112,76,76,0,90);$shape.AddArc(4,112,76,76,90,90);$shape.CloseFigure()
function Get-WallBrush($hex){[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($hex))}
$g.FillPath((Get-WallBrush '#5A5FE0'),$shape)
$g.SetClip($shape)
$g.FillEllipse((Get-WallBrush '#E4E7FF'),102,34,50,50)
$hills=[Drawing.Drawing2D.GraphicsPath]::new()
$hills.AddBezier(-10,115,78,1,71,162,207,83)
$hills.AddLine(207,83,207,210);$hills.AddLine(207,210,-10,210);$hills.CloseFigure()
$g.FillPath((Get-WallBrush '#9EA3F7'),$hills)
$hills.Reset();$hills.AddBezier(-15,139,85,190,90,72,203,119)
$hills.AddLine(203,119,203,210);$hills.AddLine(203,210,-15,210);$hills.CloseFigure()
$g.FillPath((Get-WallBrush '#232445'),$hills)
$g.Dispose()
$ms=[IO.MemoryStream]::new();$img.Save($ms,[Drawing.Imaging.ImageFormat]::Png);$img.Dispose()
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\MuseWall.ico"))
$writer.Write([byte[]](0,0,1,0,1,0,192,192,0,0,1,0,32,0))
$writer.Write([int]$ms.Length);$writer.Write([int]22);$writer.Write($ms.ToArray());$writer.Dispose();$ms.Dispose()
