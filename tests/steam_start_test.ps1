# Steam's exe keeps the game's code encrypted until it runs, so the hook has to wait for it (src\asi\game_build.h).
# This locks a copy of the GOG exe in a similar way, with a made-up loader, and checks that the hook then installs
# the same fixes as for the GOG exe. Nothing of Steam is used. Build first.
#   steam_start_test.ps1 -GameCopy <copy of the GOG game with the original Engine folder>
# The game starts twice for a moment and is stopped as soon as the hook is ready.
param([Parameter(Mandatory = $true)][string]$GameCopy)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$script:fails = 0
function Check($ok, $what) { if ($ok) { "PASS  $what" } else { $script:fails++; "FAIL  $what" } }
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('cochd-steam-' + [guid]::NewGuid().ToString('N'))
$engine = "$tmp\Engine"
New-Item -ItemType Directory "$engine\scripts", "$tmp\mods" | Out-Null

. "$PSScriptRoot\lock-exe.ps1"
function Get-HookLog([byte[]]$exe) {
    [IO.File]::WriteAllBytes("$engine\CoCMainWin32.exe", $exe)
    $log = "$engine\scripts\CoCHD.log"
    Remove-Item $log -ErrorAction SilentlyContinue
    $p = Start-Process "$engine\CoCMainWin32.exe" -WorkingDirectory $engine -PassThru -WindowStyle Hidden
    $text = ''
    for ($i = 0; $i -lt 400 -and $text -notmatch 'film grain' -and -not ($i -gt 20 -and $p.HasExited); $i++) {
        Start-Sleep -Milliseconds 10
        if (Test-Path $log) { $f = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite'); $r = New-Object IO.StreamReader $f; $text = $r.ReadToEnd(); $r.Close() }
    }
    if (-not $p.HasExited) { $p.Kill() }
    $p.WaitForExit()
    $text -split "`r?`n"
}
try {
    Copy-Item "$GameCopy\Engine\*.dll" $engine
    Copy-Item "$root\payload\Engine\dinput8.dll" $engine -Force
    Copy-Item "$root\out\obj\CoCHD.asi" "$engine\scripts"
    $ini = [IO.File]::ReadAllText("$root\payload\Engine\scripts\CoCHD.ini") -replace '(?m)^Log=0', 'Log=1' -replace '(?m)^LoadingScreenTime=0', 'LoadingScreenTime=10' `
        -replace '(?m)^InfiniteAmmo=0', 'InfiniteAmmo=1' -replace '(?m)^ScreenShake=100', 'ScreenShake=50'
    [IO.File]::WriteAllText("$engine\scripts\CoCHD.ini", $ini)
    $exe = [IO.File]::ReadAllBytes("$GameCopy\Engine\CoCMainWin32.exe")
    $gog = Get-HookLog ([byte[]]$exe.Clone())
    $steam = Get-HookLog (Lock-Exe ([byte[]]$exe.Clone()))
    function Fixes($log) { @($log | Where-Object { $_ -match '^(mods|bodies|scripts|loading screens|hooks|lamp glow|walk|film grain|accessib|cheat|legal|mouse|camera|field|ui|save|keys|look)' -and $_ -notmatch '0x|[0-9A-F]{8}' }) }
    Check (@($steam -like 'Steam: waiting for the game to start (ready)').Count -eq 1) 'the hook waits while the code is locked'
    Check (@($steam -like 'Steam: the game has started, its code is the same*').Count -eq 1) 'the unlocked code is recognized'
    Check (-not ($gog -like 'Steam:*')) "the GOG exe doesn't wait"
    $a = Fixes $gog; $b = Fixes $steam
    Check ($a.Count -gt 8 -and -not (Compare-Object $a $b)) "the same fixes are installed ($($a.Count) log lines)"
    Compare-Object $a $b | ForEach-Object { '      {0} {1}' -f $_.SideIndicator, $_.InputObject }
    if ($script:fails) { '--- GOG'; $gog; '--- locked'; $steam }
}
finally { Remove-Item $tmp -Recurse -Force }
if ($script:fails) { "$($script:fails) FAILED"; exit 1 } else { 'all passed' }
