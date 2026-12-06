# Saves the launcher icon as assets\icon.png (1024 x 1024) for the macOS and Linux builds.
#   tools\icon-png.ps1
. (Join-Path $PSScriptRoot 'Draw-Icon.ps1')
$out = Join-Path (Split-Path $PSScriptRoot -Parent) 'assets\icon.png'
$bmp = New-IconBitmap 1024
$bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
Write-Host "== $out"
