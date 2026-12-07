# Takes the documentation screenshots in docs\images from a clean copy of the game, so they show no personal data.
#
#   tools\screenshots.ps1 [-Game <game folder>] [-Out docs\images]
#
# The clean copy (out\demo-game) holds only what the windows read: the game's exe and fmodex.dll,
# the launcher's default settings files from payload\, the five built-in mod packs, and an empty
# placeholder for dcotemod.exe. The launcher and
# setup open it with /demo=, which shows it as C:\GOG Games\Call of Cthulhu - DCotE. Nothing is saved: /snapshot
# closes each window after its pictures are taken.
#
# Build first (build.ps1). The windows show on screen, on top, for a few seconds each.
param(
    [string]$Game,
    [string]$Out,
    [string]$Launcher,
    [string]$Setup
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (-not $Out) { $Out = Join-Path $root 'docs\images' }
if (-not $Launcher) { $Launcher = Join-Path $root 'out\obj\CoCDCoTELauncher.exe' }
if (-not $Setup) { $Setup = Join-Path $root 'out\CoCHD_Setup.exe' }
foreach ($f in $Launcher, $Setup) { if (-not (Test-Path $f)) { throw "$f is missing. Run build.ps1 first." } }

if (-not $Game) {
    # the GOG install, as the setup finds it
    foreach ($key in 'HKLM:\SOFTWARE\WOW6432Node\GOG.com\Games\*', 'HKLM:\SOFTWARE\GOG.com\Games\*') {
        $hit = Get-ItemProperty $key -ErrorAction SilentlyContinue | Where-Object { $_.path -and (Test-Path (Join-Path $_.path 'Engine\CoCMainWin32.exe')) } | Select-Object -First 1
        if ($hit) { $Game = $hit.path; break }
    }
    if (-not $Game) { throw 'The game was not found. Pass -Game <game folder>.' }
}

$demo = Join-Path $root 'out\demo-game'
if (Test-Path $demo) { Remove-Item $demo -Recurse -Force }
New-Item -ItemType Directory -Force "$demo\Engine", "$demo\mods" | Out-Null
Copy-Item "$Game\Engine\CoCMainWin32.exe", "$Game\Engine\fmodex.dll" "$demo\Engine\"
Copy-Item "$root\payload\Engine\*" "$demo\Engine\" -Recurse
Copy-Item "$root\payload\ModPacks" "$demo\mods\ModPacks" -Recurse
# the Mods page only checks that dcotemod.exe is there; it never runs while the pictures are taken
New-Item -ItemType Directory -Force "$demo\_HDPatch\DCoTE-mods" | Out-Null
New-Item -ItemType File "$demo\_HDPatch\DCoTE-mods\dcotemod.exe" | Out-Null
# the Game page shows "Skip recommended": empty stand-ins for the two videos it moves aside
New-Item -ItemType Directory -Force "$demo\_HDPatch_Backup\pcvideo" | Out-Null
foreach ($v in 'legal.wmv', 'beth_logo.wmv') { New-Item -ItemType File "$demo\_HDPatch_Backup\pcvideo\$v" | Out-Null }

if (Test-Path $Out) { Get-ChildItem $Out -Filter '*.png' | Remove-Item }
foreach ($t in 'light', 'dark') {
    Start-Process $Launcher -ArgumentList '/lang=en', "/theme=$t", "/demo=`"$demo`"", "/snapshot=`"$Out`"" -Wait
    Start-Process $Setup -ArgumentList '/lang=en', "/theme=$t", "/demo=`"$demo`"", "/snapshot=`"$Out`"" -Wait
}
Remove-Item $demo -Recurse -Force
Get-ChildItem $Out -Filter '*.png' | ForEach-Object { $_.Name }
