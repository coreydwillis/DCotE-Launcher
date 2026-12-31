# End-to-end test of DCotELauncher_Setup.exe against a pristine copy of the GOG game folder.
#   e2e.ps1 -GameCopy <folder with an unpatched GOG install (at least Engine, Development\pcvideo, MainMenu)>
# Install -> verify -> update (settings must survive) -> uninstall -> byte-compare with the start state.
# The game's registry settings are saved before and restored afterwards.
param([Parameter(Mandatory)] [string]$GameCopy)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$setup = Join-Path $root 'out\DCotELauncher_Setup.exe'
$log = Join-Path $env:TEMP 'DCotELauncher_Setup.log'
$regKey = 'HKCU\Software\Bethesda Softworks\Call Of Cthulhu DCoTE'
$regBackup = Join-Path $env:TEMP 'cochd_e2e_registry.reg'
# the Apps & Features entry of a patch installed in the real game: the test install takes it over
$uninstKey = 'HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\DCoTELauncher'
$uninstBackup = Join-Path $env:TEMP 'cochd_e2e_uninstall.reg'
$script:fails = 0
function Check($ok, $what) { if ($ok) { "PASS  $what" } else { $script:fails++; "FAIL  $what" } }
function Snap($dir) {
    # device*.txt are written by the game itself on every start
    Get-ChildItem $dir -Recurse -File | Where-Object { $_.Name -notlike 'device*.txt' } | Sort-Object FullName |
        ForEach-Object { '{0}|{1}' -f $_.FullName.Substring($dir.Length), (Get-FileHash $_.FullName -Algorithm SHA1).Hash }
}
function Setup([string[]]$a) {
    $p = Start-Process $setup -ArgumentList $a -Wait -PassThru
    # an uninstall started from the game folder continues in a temporary copy
    Start-Sleep -Milliseconds 500
    while (Get-Process DCotELauncher_Uninstall -ErrorAction SilentlyContinue) { Start-Sleep -Milliseconds 300 }
    $p.ExitCode
}

reg export $regKey $regBackup /y | Out-Null
$hadUninst = Test-Path "Registry::$uninstKey"
if ($hadUninst) { reg export $uninstKey $uninstBackup /y | Out-Null }
try {
    $before = Snap $GameCopy
    $exeBefore = (Get-FileHash "$GameCopy\Engine\CoCMainWin32.exe" -Algorithm SHA1).Hash

    "== install"
    $rc = Setup @('/install', '/silent', "/dir=`"$GameCopy`"", '/nodesktop', '/nostartmenu')
    Check ($rc -eq 0) "setup exit code 0 ($rc)"
    Get-Content $log -Encoding UTF8 | Select-String '^!!' | ForEach-Object { "      log: $_" }
    foreach ($f in Get-ChildItem "$root\payload\Engine" -File -Recurse) {
        $rel = $f.FullName.Substring("$root\payload\".Length)
        Check ((Get-FileHash $f.FullName).Hash -eq (Get-FileHash "$GameCopy\$rel").Hash) "installed $rel"
    }
    Check ((Get-FileHash "$root\out\obj\CoCHD.asi").Hash -eq (Get-FileHash "$GameCopy\Engine\scripts\CoCHD.asi").Hash) 'installed CoCHD.asi'
    Check ((Get-FileHash "$root\out\obj\DCotELauncher.exe").Hash -eq (Get-FileHash "$GameCopy\Engine\DCotELauncher.exe").Hash) 'launcher installed'
    Check ((Get-FileHash "$root\out\obj\CoCDCoTELauncher.exe").Hash -eq (Get-FileHash "$GameCopy\Engine\CoCDCoTELauncher.exe").Hash) 'GOG Settings forwarder installed'
    Check (Test-Path "$GameCopy\_DCoTELauncher_Backup\Engine\CoCDCoTELauncher.exe") 'original launcher backed up'
    $a = [IO.File]::ReadAllBytes("$GameCopy\_DCoTELauncher_Backup\Engine\CoCMainWin32.exe"); $b = [IO.File]::ReadAllBytes("$GameCopy\Engine\CoCMainWin32.exe")
    $d = @(0..($a.Length - 1) | Where-Object { $a[$_] -ne $b[$_] })
    Check ($d.Count -eq 1 -and ($b[$d[0]] -band 0x20) -and ($b[$d[0]] -bxor $a[$d[0]]) -eq 0x20) 'exe: only the Large Address Aware bit changed'
    Check (-not (Test-Path "$GameCopy\Development\pcvideo\beth_logo.wmv") -and (Test-Path "$GameCopy\_DCoTELauncher_Backup\pcvideo\beth_logo.wmv")) 'logo videos moved aside'
    Check (-not (Test-Path "$GameCopy\Development\pcvideo\legal.wmv") -and (Test-Path "$GameCopy\_DCoTELauncher_Backup\pcvideo\legal.wmv")) 'legal video moved aside'
    Check (Test-Path "$GameCopy\Development\pcvideo\credits.wmv") 'story videos stay'
    Check (Test-Path "$GameCopy\_DCoTELauncher\DCotELauncher_Setup.exe") 'uninstaller copy'
    Check (Test-Path "$GameCopy\_DCoTELauncher\README.txt") 'readme'
    Check (Test-Path "$GameCopy\_DCoTELauncher\CREDITS.md") 'credits'
    foreach ($license in 'License.txt') {
        $source = if ($license -eq 'License.txt') { "$root\LICENSE" } else { "$root\payload\licenses\$license" }
        Check ((Get-FileHash $source).Hash -eq (Get-FileHash "$GameCopy\_DCoTELauncher\licenses\$license").Hash) "installed $license"
    }
    $tool = "$GameCopy\_DCoTELauncher\DCoTE-mods\dcotemod.exe"
    foreach ($f in 'dcotemod.exe', 'functiontable.csv', 'fixtable.csv', 'LICENSE.txt', 'LICENSE-sucklead-DCoTETools.txt') {
        Check (Test-Path "$GameCopy\_DCoTELauncher\DCoTE-mods\$f") "bundled DCoTE-mods\$f"
    }
    Check ((& $tool version) -like 'dcotemod *') 'bundled dcotemod.exe runs'
    Check (Test-Path "$GameCopy\Dark Corners of the Earth Launcher.lnk") 'shortcut in game folder'
    $k = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\DCoTELauncher' -ErrorAction SilentlyContinue
    Check ($k -and $k.InstallLocation -eq $GameCopy) 'Apps & Features entry'
    $s = Get-ItemProperty 'HKCU:\Software\Bethesda Softworks\Call Of Cthulhu DCoTE\Settings'
    Check ($s.MultisampleMode -eq 4 -and $s.VideoModeSet -eq 1 -and $s.ScreenWidth -ge 640 -and $s.ScreenHeight -ge 480) "registry defaults without resolution cap (MSAA $($s.MultisampleMode), $($s.ScreenWidth)x$($s.ScreenHeight))"
    Check (-not (Test-Path "$GameCopy\Engine\scripts\CallOfCthulhu.WidescreenFix.asi")) 'legacy widescreen plugin is not installed'

    "== launcher reads the installation"
    $snap = Join-Path $env:TEMP 'cochd_e2e_snap'
    if (Test-Path $snap) { Remove-Item $snap -Recurse -Force }
    Start-Process "$GameCopy\Engine\DCotELauncher.exe" -ArgumentList "/snapshot=`"$snap`"" -Wait
    Check (@(Get-ChildItem $snap -Filter 'launcher-*.png' | Where-Object { $_.Name -notlike 'launcher-controller-debug-*' }).Count -eq 15) 'launcher renders all pages from the installed copy'

    "== a script pack, applied with the bundled dcotemod.exe (what Play does)"
    if ((Test-Path "$GameCopy\Scripts") -and (Test-Path "$GameCopy\mods\ModPacks\all-weapons\modpack.json")) {
        & $tool mods enable all-weapons --game $GameCopy | Out-Null
        $out = & $tool mods apply --game $GameCopy 2>&1
        Check ($LASTEXITCODE -eq 0) "mods apply exit code 0 ($LASTEXITCODE)"
        $out | Select-String '^ERROR' | ForEach-Object { "      $_" }
        Check (@(Get-ChildItem "$GameCopy\mods" -Recurse -File -Filter *.bat -ErrorAction SilentlyContinue).Count -gt 0) 'script bundles written into mods\'
        # the uninstall keeps the player's on/off list by design; this test started without one
        Remove-Item "$GameCopy\mods\ModPacks\modpacks.json" -ErrorAction SilentlyContinue
    } else {
        'SKIP  script pack (requires Scripts and an imported All Weapons pack)'
    }

    "== update keeps settings"
    (Get-Content "$GameCopy\Engine\scripts\CoCHD.ini") -replace '^Sens=.*', 'Sens=4.2' -replace '^GodMode=0$', 'GodMode=1' -replace '^FovScale=.*', 'FovScale=1.175' -replace '^Headphones=0$', 'Headphones=1' |
        Set-Content "$GameCopy\Engine\scripts\CoCHD.ini"
    Copy-Item "$GameCopy\_DCoTELauncher_Backup\pcvideo\legal.wmv" "$GameCopy\Development\pcvideo\legal.wmv"
    $rc = Setup @('/install', '/silent', "/dir=`"$GameCopy`"", '/nodesktop', '/nostartmenu')
    Check ($rc -eq 0) "update exit code 0 ($rc)"
    Check ((Select-String -Path "$GameCopy\Engine\scripts\CoCHD.ini" -Pattern '^Sens=4.2$' -Quiet)) 'CoCHD.ini kept'
    Check ((Select-String -Path "$GameCopy\Engine\scripts\CoCHD.ini" -Pattern '^GodMode=1$' -Quiet)) 'cheat setting kept on update'
    Check ((Select-String -Path "$GameCopy\Engine\scripts\CoCHD.ini" -Pattern '^FovScale=1\.175$' -Quiet)) 'custom field of view kept on update'
    Check ((Select-String -Path "$GameCopy\Engine\scripts\CoCHD.ini" -Pattern '^Headphones=1$' -Quiet)) 'headphone profile kept on update'
    Check ((-not (Test-Path "$GameCopy\Development\pcvideo\legal.wmv")) -and (Test-Path "$GameCopy\_DCoTELauncher_Backup\pcvideo\legal.wmv")) 'update reapplies skip state when an identical active video reappears'
    Check ((Get-FileHash "$GameCopy\_DCoTELauncher_Backup\Engine\CoCMainWin32.exe" -Algorithm SHA1).Hash -eq $exeBefore) 'backup still holds the original exe'
    Check ((Get-FileHash "$GameCopy\_DCoTELauncher_Backup\Engine\CoCDCoTELauncher.exe" -Algorithm SHA1).Hash -eq 'B890A414C525FB44DC0E24223F43849AE5AEBB8A') 'backup still holds the original launcher'

    # what the launcher adds for the Czech dub and ReShade, and older versions for a texture pack (made up here), has to go with it
    New-Item -ItemType Directory -Force "$GameCopy\mods\.VoicePacks\Czech\Pc Sound\Voice" | Out-Null
    'x' | Set-Content "$GameCopy\mods\.VoicePacks\Czech\Pc Sound\Voice\a.ogg"
    New-Item -ItemType Directory -Force "$GameCopy\mods\.TexturePacks\SharpCorners\MainMenu", "$GameCopy\Engine\reshade-shaders\Shaders" | Out-Null
    'x' | Set-Content "$GameCopy\mods\.TexturePacks\SharpCorners\MainMenu\a.dds"
    'x' | Set-Content "$GameCopy\Engine\reshade-shaders\Shaders\a.fx"
    'Engine\reshade-shaders\Shaders\a.fx' | Set-Content "$GameCopy\_DCoTELauncher\ReShade-files.txt"

    "== uninstall (Apps & Features path: the copy in _DCoTELauncher)"
    $edited = "$GameCopy\mods\ModPacks\dcote-launcher-snail-mail\modpack.json"
    Add-Content -LiteralPath $edited -Value ' '      # a pack the player has changed
    $p = Start-Process "$GameCopy\_DCoTELauncher\DCotELauncher_Setup.exe" -ArgumentList '/uninstall', '/silent' -Wait -PassThru
    Start-Sleep -Milliseconds 500
    while (Get-Process DCotELauncher_Uninstall -ErrorAction SilentlyContinue) { Start-Sleep -Milliseconds 300 }
    Get-Content $log -Encoding UTF8 | Select-String '^!!' | ForEach-Object { "      log: $_" }
    Check (Test-Path $edited) 'an edited built-in pack stays'
    Remove-Item (Split-Path $edited) -Recurse
    Check (-not (Test-Path "$GameCopy\mods\ModPacks\dcote-launcher-fast-as-fuck")) 'an unchanged built-in pack is removed'
    $after = Snap $GameCopy
    $diff = Compare-Object $before $after | ForEach-Object { '{0} {1}' -f $_.SideIndicator, $_.InputObject }
    Check (@($diff).Count -eq 0) 'game folder byte-identical to the start'
    $diff | ForEach-Object { "      $_" }
    Check (-not (Test-Path "$GameCopy\mods\.VoicePacks")) 'Czech dub removed'
    Check (-not (Test-Path "$GameCopy\mods\.TexturePacks") -and -not (Test-Path "$GameCopy\Engine\reshade-shaders")) 'texture pack and ReShade files removed'
    Check (-not (Test-Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\DCoTELauncher')) 'Apps & Features entry removed'
    Start-Sleep 4
    Check (-not (Test-Path (Join-Path $env:TEMP 'DCotELauncher-*'))) 'temporary uninstaller removed itself'
}
finally {
    # reg.exe reports success on stderr: run it through cmd so PowerShell does not treat that as an error
    cmd /c "reg delete `"$regKey`" /f >nul 2>nul & reg import `"$regBackup`" >nul 2>nul"
    if ($hadUninst) { cmd /c "reg import `"$uninstBackup`" >nul 2>nul" }
    "(game registry settings restored)"
}
"== $(if ($script:fails) { "$($script:fails) FAILED" } else { 'ALL PASSED' })"
exit $script:fails
