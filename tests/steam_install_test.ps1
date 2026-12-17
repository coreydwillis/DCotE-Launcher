# Installing next to Steam's version of the game: its exe is never changed, and it has its own shortcuts and Apps &
# Features entry, so it can be installed together with the GOG version. Build first.
#   steam_install_test.ps1 -GameCopy <copy of the original GOG game>
# Works on a small locked copy. The game's registry settings are put back afterward.
param([Parameter(Mandatory = $true)][string]$GameCopy)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$script:fails = 0
function Check($ok, $what) { if ($ok) { "PASS  $what" } else { $script:fails++; "FAIL  $what" } }
. "$PSScriptRoot\lock-exe.ps1"
$setup = "$root\out\DCotELauncher_Setup.exe"
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\DCoTELauncher'
$steamKey = $key + 'Steam'
if (Test-Path $steamKey) { throw 'The launcher is installed for a Steam version on this PC. This test would remove its entry.' }
$reg = 'HKCU\Software\Bethesda Softworks\Call Of Cthulhu DCoTE'
$saved = Join-Path ([IO.Path]::GetTempPath()) 'cochd_steam_registry.reg'
Remove-Item $saved -ErrorAction SilentlyContinue
& reg.exe export $reg $saved /y 2>&1 | Out-Null
$gogEntry = if (Test-Path $key) { (Get-ItemProperty $key | Select-Object DisplayName, DisplayVersion, InstallLocation | ConvertTo-Json) }
$dir = Join-Path ([IO.Path]::GetTempPath()) ('cochd-steam-' + [guid]::NewGuid().ToString('N'))
function Snap { @(Get-ChildItem $dir -Recurse -File | Sort-Object FullName | ForEach-Object { '{0} {1}' -f $_.FullName.Substring($dir.Length), (Get-FileHash $_.FullName).Hash }) }
function Run-Setup([string[]]$with) { (Start-Process $setup -ArgumentList ($with + "/dir=`"$dir`"", '/silent') -Wait -PassThru).ExitCode }
try {
    New-Item -ItemType Directory "$dir\Development\pcvideo" | Out-Null
    Copy-Item "$GameCopy\Engine" $dir -Recurse
    'video' | Set-Content "$dir\Development\pcvideo\legal.wmv"
    $locked = Lock-Exe ([IO.File]::ReadAllBytes("$GameCopy\Engine\CoCMainWin32.exe"))
    [IO.File]::WriteAllBytes("$dir\Engine\CoCMainWin32.exe", $locked)
    $exe = (Get-FileHash "$dir\Engine\CoCMainWin32.exe").Hash
    $before = Snap

    Check ((Run-Setup '/install', '/nodesktop', '/nostartmenu') -eq 0 -and (Test-Path "$dir\Engine\scripts\CoCHD.asi")) 'the setup accepts the Steam version'
    Check ((Get-FileHash "$dir\Engine\CoCMainWin32.exe").Hash -eq $exe) "its exe isn't changed"
    Check (-not (Test-Path "$dir\_DCoTELauncher_Backup\Engine\CoCMainWin32.exe")) 'and not backed up, because Steam can replace it'
    $entry = Get-ItemProperty $steamKey -ErrorAction SilentlyContinue
    Check ($entry.DisplayName -like '*(Steam)' -and $entry.InstallLocation -eq $dir) 'it has its own Apps & Features entry'
    Check (Test-Path "$dir\Dark Corners of the Earth Launcher (Steam).lnk") 'and its own shortcut'
    $asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root\out\obj\DCotELauncher.exe"))
    $any = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
    $asm.GetType('CoCHD.PatchSettings').GetMethod('SetLargeAddressAware', $any).Invoke($null, [object[]]([string]$dir, $true)) | Out-Null
    Check ((Get-FileHash "$dir\Engine\CoCMainWin32.exe").Hash -eq $exe) "the launcher doesn't change the exe either"
    Check ((Run-Setup '/install', '/nodesktop', '/nostartmenu') -eq 0) 'an update works'

    Check ((Run-Setup '/uninstall') -eq 0) 'uninstalled'
    $after = Snap
    Check (-not (Compare-Object $before $after)) 'every file is as before'
    Compare-Object $before $after | ForEach-Object { '      {0} {1}' -f $_.SideIndicator, $_.InputObject }
    Check (-not (Test-Path $steamKey)) 'its Apps & Features entry is gone'
    $now = if (Test-Path $key) { (Get-ItemProperty $key | Select-Object DisplayName, DisplayVersion, InstallLocation | ConvertTo-Json) }
    Check ($now -eq $gogEntry) "the GOG version's entry is untouched"
}
finally {
    if (Test-Path $saved) { & reg.exe delete $reg /f 2>&1 | Out-Null; & reg.exe import $saved 2>&1 | Out-Null; Remove-Item $saved }
    Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
    if (Test-Path $steamKey) { Remove-Item $steamKey -Recurse }
}
if ($script:fails) { "$($script:fails) FAILED"; Get-Content "$([IO.Path]::GetTempPath())DCotELauncher_Setup.log" | Select-Object -Last 8; exit 1 } else { 'all passed' }
