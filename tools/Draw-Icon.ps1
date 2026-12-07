# Draws the launcher icon (assets\icon.svg, the DCoTE Mod Studio icon in amber and violet) at any size.
# Used by build.ps1 for the .ico and by tools\icon-png.ps1 for the PNG the macOS and Linux builds use.
Add-Type -AssemblyName System.Drawing
function Get-Color([int]$rgb) { [System.Drawing.Color]::FromArgb(255, ($rgb -shr 16) -band 255, ($rgb -shr 8) -band 255, $rgb -band 255) }
function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.ScaleTransform($size / 256.0, $size / 256.0)
    # rounded square with an amber border
    $box = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 88
    $box.AddArc(8, 8, $d, $d, 180, 90); $box.AddArc(248 - $d, 8, $d, $d, 270, 90)
    $box.AddArc(248 - $d, 248 - $d, $d, $d, 0, 90); $box.AddArc(8, 248 - $d, $d, $d, 90, 90); $box.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush (Get-Color 0x1d1d1d)), $box)
    $g.DrawPath((New-Object System.Drawing.Pen (Get-Color 0xe0a03c), 8), $box)
    # the eye
    $eye = New-Object System.Drawing.Drawing2D.GraphicsPath
    $eye.AddBezier(28, 128, 68, 64, 188, 64, 228, 128); $eye.AddBezier(228, 128, 188, 192, 68, 192, 28, 128); $eye.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush (Get-Color 0xe0e0e0)), $eye)
    $violet = New-Object System.Drawing.Pen (Get-Color 0xa77bd0), 6
    $g.FillEllipse((New-Object System.Drawing.SolidBrush (Get-Color 0x6a3d8f)), 84, 84, 88, 88)
    $g.DrawEllipse($violet, 84, 84, 88, 88)
    $g.FillEllipse((New-Object System.Drawing.SolidBrush (Get-Color 0x101010)), 119, 94, 18, 68)
    # three tentacles
    $t = New-Object System.Drawing.Pen (Get-Color 0xa77bd0), 10
    $t.StartCap = 'Round'; $t.EndCap = 'Round'
    $g.DrawBezier($t, 94, 196, 99.33, 205.33, 98, 213.33, 90, 220)
    $g.DrawLine($t, 128, 198, 128, 220)
    $g.DrawBezier($t, 162, 196, 156.67, 205.33, 158, 213.33, 166, 220)
    $g.Dispose()
    $bmp
}
