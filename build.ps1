# Builds the Dark Corners of the Earth Launcher: CoCHD.asi (MSVC x86),
# DCotELauncher.exe (the launcher) and DCotELauncher_Setup.exe (C#, .NET Framework 4).
# Output: out\DCotELauncher_Setup.exe (single file, everything embedded) and out\release\ (the setup and its SHA-256, for upload)
#
# -DCoTEMod: the dist folder of a DCoTE-mods build (https://github.com/coreydwillis/DCoTE-mods, .\build.ps1 there).
# Its dcotemod.exe is installed into _HDPatch\DCoTE-mods, so the launcher can apply mod packs that edit level
# scripts. Defaults to ..\DCoTE-mods\dist next to this repository.
# -HookOnly: builds only CoCHD.asi, which DCoTE Mod Studio comes with. It doesn't need dcotemod.exe.
param([string]$DCoTEMod, [switch]$HookOnly)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$src = Join-Path $root 'src'
$payload = Join-Path $root 'payload'
$out = Join-Path $root 'out'
$obj = Join-Path $out 'obj'
New-Item -ItemType Directory -Force $obj | Out-Null

# the newest Visual Studio or Build Tools with the C++ tools
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vs = if (Test-Path $vswhere) { & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath }
if (-not $vs) { throw 'Visual Studio Build Tools with "Desktop development with C++" is needed.' }
$vcvars = Join-Path $vs 'VC\Auxiliary\Build\vcvars32.bat'
$csc = Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$fw = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319'

function Invoke-Checked([string]$what, [scriptblock]$cmd) {
    & $cmd
    if ($LASTEXITCODE -ne 0) { throw "$what failed (exit $LASTEXITCODE)" }
}

# --- dcotemod.exe (checked first, so a release never ships without it) ----------------------------
if (-not $HookOnly) {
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
}

# --- CoCHD.asi ----------------------------------------------------------------------------------
Write-Host '== CoCHD.asi'
Invoke-Checked 'CoCHD.asi' {
    cmd /c "call `"$vcvars`" >nul 2>nul && cd /d `"$obj`" && rc /nologo /fo cochd.res `"$src\asi\cochd.rc`" && cl /nologo /W3 /WX /O1 /LD /GS- /MT /D_CRT_SECURE_NO_WARNINGS `"$src\asi\cochd.c`" cochd.res /link winmm.lib user32.lib kernel32.lib shell32.lib setupapi.lib hid.lib ws2_32.lib /OUT:CoCHD.asi"
}

# Mod Studio compares the numeric Windows file version when updating the shared hook.
$version = ([regex]::Match((Get-Content "$src\common\Text.cs" -Raw), 'Text = "([^"]+)"')).Groups[1].Value
$hook = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $obj 'CoCHD.asi'))
$hookVersion = '{0}.{1}.{2}' -f $hook.FileMajorPart, $hook.FileMinorPart, $hook.FileBuildPart
if ($hookVersion -ne $version) { throw "CoCHD.asi version $hookVersion must match launcher $version. Check FILEVERSION in cochd.rc." }
if ($HookOnly) { Write-Host "== done: $(Join-Path $obj 'CoCHD.asi') $hookVersion"; return }

Write-Host '== DCoTEMovement.asi'
Invoke-Checked 'DCoTEMovement.asi' {
    cmd /c "call `"$vcvars`" >nul 2>nul && cd /d `"$obj`" && cl /nologo /W3 /WX /O1 /LD /MT /D_CRT_SECURE_NO_WARNINGS `"$root\tools\multiplayer\movement.c`" /link ws2_32.lib shell32.lib /OUT:DCoTEMovement.asi"
}

# --- icon (generated, so the package carries no game artwork): assets\icon.svg, the DCoTE Mod Studio icon in amber and violet --
$ico = Join-Path $obj 'cochd.ico'
. (Join-Path $PSScriptRoot 'tools\Draw-Icon.ps1')
$frames = foreach ($size in 256, 48, 32, 16) {
    $bmp = New-IconBitmap $size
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

# --- languages (a build never ships with a text missing in one of them) ------------------------------
Write-Host '== languages'
& "$root\tests\languages_test.ps1" -Base ''
if ($LASTEXITCODE -ne 0) { throw 'The languages are out of sync. See above.' }

# --- C# ---------------------------------------------------------------------------------------
$refs = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'Microsoft.CSharp.dll', 'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll') |
    ForEach-Object { "/reference:$fw\$_" }
$common = Get-ChildItem "$src\common\*.cs" | ForEach-Object { $_.FullName }
$cscBase = @('/nologo', '/target:winexe', '/optimize+', '/warnaserror+', '/platform:anycpu', '/langversion:7.3',
             "/win32manifest:$src\app.manifest", "/win32icon:$ico", '/utf8output') + $refs

Write-Host '== DCotELauncher.exe'
$launcher = Join-Path $obj 'DCotELauncher.exe'
Invoke-Checked 'launcher' { & $csc @cscBase "/out:$launcher" "/resource:$payload\Engine\scripts\CoCHD.ini,CoCHD.ini" "/resource:$root\assets\icon.png,launcher.png" "/resource:$root\assets\mod-studio.png,mod-studio.png" @common (Get-ChildItem "$src\launcher\*.cs" | ForEach-Object { $_.FullName }) }

Write-Host '== GOG Settings forwarder'
$gogLauncher = Join-Path $obj 'CoCDCoTELauncher.exe'
Invoke-Checked 'GOG Settings forwarder' { & $csc @cscBase /nowarn:0649 "/out:$gogLauncher" @common "$src\compat\GogLauncher.cs" }

Write-Host '== DCotELauncher_Setup.exe'
# Engine and built-in mod pack files are installed into the game folder.
$resources = @()
foreach ($f in Get-ChildItem "$payload\Engine", "$payload\mods" -File -Recurse) {
    $rel = $f.FullName.Substring($payload.Length + 1).Replace('\', '/')
    $resources += "/resource:$($f.FullName),payload/$rel"
}
# dcotemod.exe (DCoTE-mods, MIT) with the tables it reads and its license notices: installed into _HDPatch\DCoTE-mods
foreach ($f in $dcotemodFiles) { $resources += "/resource:$(Join-Path $DCoTEMod $f),payload/DCoTE-mods/$f" }
$resources += "/resource:$obj\CoCHD.asi,payload/Engine/scripts/CoCHD.asi"
$resources += "/resource:$obj\DCoTEMovement.asi,payload/doc/Multiplayer/DCoTEMovement.asi"
$resources += "/resource:$payload\Engine\scripts\CoCHD.ini,payload/doc/Multiplayer/CoCHD-preview.ini"
foreach ($file in 'lobby.ps1', 'prepare.ps1', 'scripts/01_house/house1.hfs', 'scripts/01_house/multiplayer/proxy.hfs') {
    $resources += "/resource:$(Join-Path "$root\tools\multiplayer" $file),payload/doc/Multiplayer/$file"
}
$resources += "/resource:$launcher,payload/Engine/DCotELauncher.exe"
$resources += "/resource:$gogLauncher,payload/Engine/CoCDCoTELauncher.exe"
$resources += "/resource:$root\README.txt,payload/doc/README.txt"
$resources += "/resource:$root\CREDITS.md,payload/doc/CREDITS.md"
$resources += "/resource:$root\THIRD-PARTY.txt,payload/doc/THIRD-PARTY.txt"
$resources += "/resource:$root\LICENSE,payload/doc/licenses/License.txt"
foreach ($f in Get-ChildItem "$payload\licenses" -File) { $resources += "/resource:$($f.FullName),payload/doc/licenses/$($f.Name)" }
$setupName = 'DCotELauncher_Setup.exe'
$setup = Join-Path $out $setupName
Invoke-Checked 'setup' { & $csc @cscBase "/out:$setup" @common (Get-ChildItem "$src\setup\*.cs" | ForEach-Object { $_.FullName }) @resources }

$hash = (Get-FileHash $setup -Algorithm SHA256).Hash
Write-Host ("== done: {0} ({1:N1} MB) SHA256 {2}" -f $setup, ((Get-Item $setup).Length / 1MB), $hash)

# --- the files for a release: the setup has everything in it ----------------------------------------
$rel = Join-Path $out 'release'
New-Item -ItemType Directory -Force $rel | Out-Null
# named like the files for the other systems: <app>_<version>_<system>
$version = [regex]::Match((Get-Content "$src\common\Text.cs" -Raw), 'Text = "([^"]+)"').Groups[1].Value
$relName = "DCoTE_Launcher_${version}_Windows_Setup.exe"
Get-ChildItem $rel -File | Remove-Item
Copy-Item $setup "$rel\$relName"
"$hash *$relName" | Set-Content "$rel\$relName.sha256" -Encoding ASCII
Write-Host "== release: $rel"
