# Builds the Dark Corners of the Earth Launcher: CoCHD.asi (MSVC x86),
# CoCDCoTELauncher.exe (the launcher) and CoCHD_Setup.exe (C#, .NET Framework 4).
# Output: out\CoCHD_Setup.exe (single file, everything embedded) and out\release\ (package for upload)
#
# -DCoTEMod: the dist folder of a DCoTE-mods build (https://github.com/coreydwillis/DCoTE-mods, .\build.ps1 there).
# Its dcotemod.exe is installed into _HDPatch\DCoTE-mods, so the launcher can apply mod packs that edit level
# scripts. Defaults to ..\DCoTE-mods\dist next to this repository.
param([string]$DCoTEMod)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$src = Join-Path $root 'src'
$payload = Join-Path $root 'payload'
$out = Join-Path $root 'out'
$obj = Join-Path $out 'obj'
New-Item -ItemType Directory -Force $obj | Out-Null

$vcvars = 'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars32.bat'
$csc = 'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'
$fw = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319'

function Invoke-Checked([string]$what, [scriptblock]$cmd) {
    & $cmd
    if ($LASTEXITCODE -ne 0) { throw "$what failed (exit $LASTEXITCODE)" }
}

# --- dcotemod.exe (checked first, so a release never ships without it) ----------------------------
if (-not $DCoTEMod) { $DCoTEMod = Join-Path (Split-Path $root -Parent) 'DCoTE-mods\dist' }
$dcotemodFiles = 'dcotemod.exe', 'functiontable.csv', 'fixtable.csv', 'LICENSE.txt', 'LICENSE-sucklead-DCoTETools.txt', 'CREDITS.md',
                  'LICENSE-NAudio.txt', 'LICENSE-NVorbis.txt', 'LICENSE-OggVorbisEncoder.txt', 'LICENSE-libvorbis.txt'
foreach ($f in $dcotemodFiles) {
    if (-not (Test-Path (Join-Path $DCoTEMod $f))) {
        throw "DCoTE-mods build not found: $(Join-Path $DCoTEMod $f) is missing. Run build.ps1 in DCoTE-mods, or pass -DCoTEMod <its dist folder>."
    }
}
$dcotemodVersion = & (Join-Path $DCoTEMod 'dcotemod.exe') version
if ($LASTEXITCODE -ne 0) { throw "dcotemod.exe in $DCoTEMod does not run (exit $LASTEXITCODE)" }
Write-Host "== bundling $dcotemodVersion"

# --- CoCHD.asi ----------------------------------------------------------------------------------
Write-Host '== CoCHD.asi'
Invoke-Checked 'CoCHD.asi' {
    cmd /c "call `"$vcvars`" >nul 2>nul && cd /d `"$obj`" && rc /nologo /fo cochd.res `"$src\asi\cochd.rc`" && cl /nologo /W3 /WX /O1 /LD /GS- /MT /D_CRT_SECURE_NO_WARNINGS `"$src\asi\cochd.c`" cochd.res /link winmm.lib user32.lib kernel32.lib shell32.lib setupapi.lib hid.lib /OUT:CoCHD.asi"
}

# --- icon (generated, so the package carries no game artwork): assets\icon.svg, the DCoTE Mod Studio icon in amber and violet --
$ico = Join-Path $obj 'cochd.ico'
Add-Type -AssemblyName System.Drawing
function Get-Color([int]$rgb) { [System.Drawing.Color]::FromArgb(255, ($rgb -shr 16) -band 255, ($rgb -shr 8) -band 255, $rgb -band 255) }
$frames = foreach ($size in 256, 48, 32, 16) {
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
    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    , @($size, $ms.ToArray())
}
$fs = [IO.File]::Create($ico)
$w = New-Object IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $s = if ($f[0] -ge 256) { 0 } else { $f[0] }
    $w.Write([byte]$s); $w.Write([byte]$s); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$f[1].Length); $w.Write([uint32]$offset)
    $offset += $f[1].Length
}
foreach ($f in $frames) { $w.Write($f[1]) }
$w.Close()

# --- C# ---------------------------------------------------------------------------------------
$refs = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'Microsoft.CSharp.dll', 'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll') |
    ForEach-Object { "/reference:$fw\$_" }
$common = Get-ChildItem "$src\common\*.cs" | ForEach-Object { $_.FullName }
$cscBase = @('/nologo', '/target:winexe', '/optimize+', '/warnaserror+', '/platform:anycpu', '/langversion:7.3',
             "/win32manifest:$src\app.manifest", "/win32icon:$ico", '/utf8output') + $refs

Write-Host '== CoCDCoTELauncher.exe'
$launcher = Join-Path $obj 'CoCDCoTELauncher.exe'
Invoke-Checked 'launcher' { & $csc @cscBase "/out:$launcher" @common (Get-ChildItem "$src\launcher\*.cs" | ForEach-Object { $_.FullName }) }

Write-Host '== CoCHD_Setup.exe'
# payload\Engine\... is installed into the game folder as is; the asi and launcher come from the build
$resources = @()
foreach ($f in Get-ChildItem "$payload\Engine" -File -Recurse) {
    $rel = $f.FullName.Substring($payload.Length + 1).Replace('\', '/')
    $resources += "/resource:$($f.FullName),payload/$rel"
}
# built-in mod packs (DCoTE-mods): installed into <game>\mods\ModPacks, listed on the launcher's Mods tab
foreach ($f in Get-ChildItem "$payload\ModPacks" -File -Recurse) {
    $rel = $f.FullName.Substring($payload.Length + 1).Replace('\', '/')
    $resources += "/resource:$($f.FullName),payload/$rel"
}
# dcotemod.exe (DCoTE-mods, MIT) with the tables it reads and its license notices: installed into _HDPatch\DCoTE-mods
foreach ($f in $dcotemodFiles) { $resources += "/resource:$(Join-Path $DCoTEMod $f),payload/DCoTE-mods/$f" }
$resources += "/resource:$obj\CoCHD.asi,payload/Engine/scripts/CoCHD.asi"
$resources += "/resource:$launcher,payload/Engine/CoCDCoTELauncher.exe"
$resources += "/resource:$root\README.txt,payload/doc/README.txt"
$resources += "/resource:$root\THIRD-PARTY.txt,payload/doc/THIRD-PARTY.txt"
foreach ($f in Get-ChildItem "$payload\licenses" -File) { $resources += "/resource:$($f.FullName),payload/doc/licenses/$($f.Name)" }
$setup = Join-Path $out 'CoCHD_Setup.exe'
Invoke-Checked 'setup' { & $csc @cscBase "/out:$setup" @common (Get-ChildItem "$src\setup\*.cs" | ForEach-Object { $_.FullName }) @resources }

$hash = (Get-FileHash $setup -Algorithm SHA256).Hash
Write-Host ("== done: {0} ({1:N1} MB) SHA256 {2}" -f $setup, ((Get-Item $setup).Length / 1MB), $hash)

# --- release package ----------------------------------------------------------------------------
$version = ([regex]::Match((Get-Content "$src\common\Text.cs" -Raw), 'Text = "([^"]+)"')).Groups[1].Value
$name = "DCoTE_Launcher_$version"
$rel = Join-Path $out "release\$name"
if (Test-Path $rel) { Remove-Item $rel -Recurse -Force }
New-Item -ItemType Directory -Force "$rel\Licenses" | Out-Null
Copy-Item $setup "$rel\CoCHD_Setup.exe"
Copy-Item "$root\README.txt" "$rel\README.txt"
Copy-Item "$root\THIRD-PARTY.txt" "$rel\Licenses\THIRD-PARTY.txt"
Copy-Item "$payload\licenses\*" "$rel\Licenses\"
Copy-Item "$root\LICENSE" "$rel\Licenses\License.txt"
"$hash *CoCHD_Setup.exe" | Set-Content "$rel\CoCHD_Setup.exe.sha256" -Encoding ASCII
$zip = Join-Path $out "release\$name.zip"
if (Test-Path $zip) { Remove-Item $zip }
# entries with forward slashes (Compress-Archive in PowerShell 5.1 writes backslashes, which other tools reject)
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$za = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    foreach ($f in Get-ChildItem $rel -Recurse -File) {
        $entry = $name + '/' + $f.FullName.Substring($rel.Length + 1).Replace([char]92, [char]47)
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($za, $f.FullName, $entry, 'Optimal')
    }
}
finally { $za.Dispose() }
Write-Host ("== release: {0} ({1:N1} MB)" -f $zip, ((Get-Item $zip).Length / 1MB))
