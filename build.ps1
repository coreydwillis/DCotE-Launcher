# MIT License - Copyright (c) 2026 Corey Willis
# Clean-room build script for Dark Corners of the Earth Launcher (Windows)
# Builds: CoCHD.asi (MSVC x86 with /GS), DCotELauncher.exe, and DCoTE_Launcher_<ver>_Windows_Setup.exe
param([string]$DCoTEMod, [switch]$HookOnly)
$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
$src = Join-Path $root 'src'
$payload = Join-Path $root 'payload'
$out = Join-Path $root 'out'
$obj = Join-Path $out 'obj'
$release = Join-Path $out 'release'
New-Item -ItemType Directory -Force $obj, $release | Out-Null

$product = Get-Content (Join-Path $root 'platforms\shared\product.json') -Raw | ConvertFrom-Json
$version = $product.version

$vswhere = 'C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe'
$vsPath = $null
if (Test-Path $vswhere) {
    $vsPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath | Select-Object -First 1
}
$vcvars = $null
if ($vsPath) {
    $vcvars = Join-Path $vsPath 'VC\Auxiliary\Build\vcvars32.bat'
}
if (-not $vcvars -or -not (Test-Path $vcvars)) {
    $vcvars = @(
        'C:\Program Files\Microsoft Visual Studio\2022\Enterprise\VC\Auxiliary\Build\vcvars32.bat',
        'C:\Program Files\Microsoft Visual Studio\2022\Professional\VC\Auxiliary\Build\vcvars32.bat',
        'C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars32.bat',
        'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars32.bat',
        'C:\Program Files\Microsoft Visual Studio\18\Enterprise\VC\Auxiliary\Build\vcvars32.bat',
        'C:\Program Files\Microsoft Visual Studio\18\Community\VC\Auxiliary\Build\vcvars32.bat',
        'C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\VC\Auxiliary\Build\vcvars32.bat'
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
}
$fw = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319'
$csc = $null
if ($vsPath) {
    $roslyn = Join-Path $vsPath 'MSBuild\Current\Bin\Roslyn\csc.exe'
    if (Test-Path $roslyn) { $csc = $roslyn }
}
if (-not $csc) {
    $csc = @(
        'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe',
        "$fw\csc.exe"
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
}

function Invoke-Checked([string]$what, [scriptblock]$cmd) {
    & $cmd
    if ($LASTEXITCODE -ne 0) { throw "$what failed (exit $LASTEXITCODE)" }
}

Write-Host "== CoCHD.asi ($version)"
if (-not $vcvars -or -not (Test-Path $vcvars)) { throw "MSVC vcvars32.bat not found" }
Invoke-Checked 'CoCHD.asi' {
    cmd /c "call `"$vcvars`" >nul 2>nul && cd /d `"$obj`" && rc /nologo /fo cochd.res `"$src\asi\cochd.rc`" && cl /nologo /W3 /O1 /LD /GS /MT /D_CRT_SECURE_NO_WARNINGS `"$src\asi\cochd.c`" cochd.res /link winmm.lib user32.lib gdi32.lib kernel32.lib shell32.lib setupapi.lib hid.lib ws2_32.lib /OUT:CoCHD.asi"
}
if ($HookOnly) {
    Write-Host "== done: $(Join-Path $obj 'CoCHD.asi')"
    return
}

$refs = @('System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'Microsoft.CSharp.dll', 'System.Web.Extensions.dll', 'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll') |
    ForEach-Object { "/reference:$fw\$_" }
$common = Get-ChildItem "$src\common\*.cs" -File | Sort-Object Name | ForEach-Object { $_.FullName }
$cscBase = @('/nologo', '/target:winexe', '/optimize+', '/platform:anycpu', '/codepage:65001',
             "/win32icon:$root\assets\icon.ico", "/win32manifest:$src\app.manifest", '/utf8output') + $refs

Write-Host "== DCotELauncher.exe ($version)"
$launcher = Join-Path $obj 'DCotELauncher.exe'
$launcherSrc = Get-ChildItem "$src\launcher\*.cs" -File | Sort-Object Name | ForEach-Object { $_.FullName }
Invoke-Checked 'DCotELauncher.exe' { & $csc @cscBase "/out:$launcher" @common @launcherSrc }

Write-Host "== CoCDCoTELauncher.exe forwarder ($version)"
$forwarder = Join-Path $obj 'CoCDCoTELauncher.exe'
Invoke-Checked 'CoCDCoTELauncher.exe' { & $csc @cscBase "/out:$forwarder" "$src\compat\LauncherForwarder.cs" }

Write-Host "== DCoTE_Launcher_${version}_Windows_Setup.exe"
$resources = @()
foreach ($f in Get-ChildItem "$payload\Engine" -File -Recurse) {
    $rel = $f.FullName.Substring($payload.Length + 1).Replace('\', '/')
    $resources += "/resource:$($f.FullName),payload/$rel"
}
$resources += "/resource:$obj\CoCHD.asi,payload/Engine/scripts/CoCHD.asi"
$resources += "/resource:$launcher,payload/Engine/DCotELauncher.exe"
$resources += "/resource:$forwarder,payload/Engine/CoCDCoTELauncher.exe"
$resources += "/resource:$root\LICENSE,payload/doc/LICENSE.txt"
$resources += "/resource:$root\THIRD-PARTY.txt,payload/doc/THIRD-PARTY.txt"
foreach ($f in Get-ChildItem "$payload\licenses" -File) {
    $resources += "/resource:$($f.FullName),payload/doc/licenses/$($f.Name)"
}
$setup = Join-Path $release "DCoTE_Launcher_${version}_Windows_Setup.exe"
$setupSrc = @(
    "$src\setup\AssemblyInfo.cs",
    "$src\setup\Program.cs",
    "$src\setup\Installer.cs",
    "$src\setup\SetupForm.cs"
)
Invoke-Checked 'Windows Setup' { & $csc @cscBase "/out:$setup" @common @setupSrc @resources }
Write-Host "== done: $setup"
