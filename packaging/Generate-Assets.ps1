$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force -Path "$PSScriptRoot\Assets" | Out-Null
function RoundedRect($g, $color, [single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $shape = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $d = 2 * $r
    $shape.AddArc($x,$y,$d,$d,180,90); $shape.AddArc($x+$w-$d,$y,$d,$d,270,90)
    $shape.AddArc($x+$w-$d,$y+$h-$d,$d,$d,0,90); $shape.AddArc($x,$y+$h-$d,$d,$d,90,90); $shape.CloseFigure()
    $brush = [System.Drawing.SolidBrush]::new([System.Drawing.ColorTranslator]::FromHtml($color))
    $g.FillPath($brush,$shape); $brush.Dispose(); $shape.Dispose()
}
function RenderIcon([int]$size) {
    $bitmap = [System.Drawing.Bitmap]::new($size,$size)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.ScaleTransform($size / 1024.0, $size / 1024.0)
    RoundedRect $g '#F5F5F7' 0 0 1024 1024 248
    RoundedRect $g '#E9E9EE' 86 86 852 852 222
    RoundedRect $g '#FFFFFF' 106 106 812 812 202
    RoundedRect $g '#D93036' 176 212 672 112 56
    RoundedRect $g '#E1E2E4' 176 404 416 76 38
    RoundedRect $g '#E1E2E4' 176 536 500 76 38
    RoundedRect $g '#D93036' 704 416 112 192 40
    $pen = [System.Drawing.Pen]::new([System.Drawing.ColorTranslator]::FromHtml('#D93036'),48)
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round; $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round; $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawLine($pen,258,765,626,765); $g.DrawLines($pen,[System.Drawing.PointF[]]@([System.Drawing.PointF]::new(534,666),[System.Drawing.PointF]::new(633,765),[System.Drawing.PointF]::new(534,864)))
    $g.FillEllipse([System.Drawing.Brushes]::White,748,428,56,56); $g.FillEllipse([System.Drawing.Brushes]::White,748,540,56,56)
    $pen.Dispose(); $g.Dispose(); return $bitmap
}
foreach ($asset in @(@('StoreLogo',50), @('Square44x44Logo',44), @('Square150x150Logo',150))) {
    $bitmap = RenderIcon $asset[1]; $bitmap.Save("$PSScriptRoot\Assets\$($asset[0]).png",[System.Drawing.Imaging.ImageFormat]::Png); $bitmap.Dispose()
}
$sizes = @(16,24,32,48,64,128,256)
$images = @()
foreach ($size in $sizes) { $bitmap = RenderIcon $size; $memory = [System.IO.MemoryStream]::new(); $bitmap.Save($memory,[System.Drawing.Imaging.ImageFormat]::Png); $images += ,$memory.ToArray(); $memory.Dispose(); $bitmap.Dispose() }
$writer = [System.IO.BinaryWriter]::new([System.IO.File]::Create("$PSScriptRoot\Assets\Brnv.ico"))
$writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i=0; $i -lt $sizes.Count; $i++) {
    $dimension = if ($sizes[$i] -eq 256) { 0 } else { $sizes[$i] }
    $writer.Write([byte]$dimension); $writer.Write([byte]$dimension); $writer.Write([byte]0); $writer.Write([byte]0)
    $writer.Write([uint16]1); $writer.Write([uint16]32); $writer.Write([uint32]$images[$i].Length); $writer.Write([uint32]$offset); $offset += $images[$i].Length
}
foreach ($bytes in $images) { $writer.Write([byte[]]$bytes) }; $writer.Dispose()
