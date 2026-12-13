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

function Set-U32([byte[]]$b, [int]$at, [uint32]$v) { [BitConverter]::GetBytes($v).CopyTo($b, $at) }
function Lock-Exe([byte[]]$b) {
    $pe = [BitConverter]::ToInt32($b, 0x3C)
    $count = [BitConverter]::ToUInt16($b, $pe + 6); $opt = $pe + 24
    $entry = [BitConverter]::ToUInt32($b, $opt + 16)
    # the code (file offsets equal addresses in this exe)
    for ($i = 0x1000; $i -lt 0x228000; $i++) { $b[$i] = $b[$i] -bxor 0x5A }
    $imports = @{ VirtualProtect = 0; GetVersionExA = 0 }
    for ($d = [BitConverter]::ToInt32($b, $opt + 104); ($dll = [BitConverter]::ToInt32($b, $d + 12)); $d += 20) {
        $names = [BitConverter]::ToInt32($b, $d); $iat = [BitConverter]::ToInt32($b, $d + 16)
        for ($i = 0; ($n = [BitConverter]::ToInt32($b, $names + $i)); $i += 4) {
            if ($n -lt 0) { continue }
            $end = [Array]::IndexOf($b, [byte]0, $n + 2)
            $name = [Text.Encoding]::ASCII.GetString($b, $n + 2, $end - $n - 2)
            if ($imports.ContainsKey($name)) { $imports[$name] = 0x400000 + $iat + $i }
        }
    }
    $code = [Collections.Generic.List[byte]]::new()
    function Add-Code([byte[]]$x) { $code.AddRange($x) }
    $data = 0x8E5800                                                                        # room for data in the section
    Add-Code (0xC7, 0x05); Add-Code ([BitConverter]::GetBytes($data + 16)); Add-Code ([BitConverter]::GetBytes(0x94))   # info.size
    Add-Code 0x68; Add-Code ([BitConverter]::GetBytes($data + 16)); Add-Code (0xFF, 0x15); Add-Code ([BitConverter]::GetBytes($imports.GetVersionExA))
    Add-Code 0x68; Add-Code ([BitConverter]::GetBytes($data)); Add-Code (0x6A, 0x40); Add-Code (0x68, 0, 0x70, 0x22, 0)
    Add-Code (0x68, 0, 0x10, 0x40, 0); Add-Code (0xFF, 0x15); Add-Code ([BitConverter]::GetBytes($imports.VirtualProtect))
    Add-Code (0xBE, 0, 0x10, 0x40, 0, 0xB9, 0, 0x70, 0x22, 0, 0x80, 0x36, 0x5A, 0x46, 0xE2, 0xFA)   # unlock: xor [esi],5A; inc esi; loop
    Add-Code 0x68; Add-Code ([BitConverter]::GetBytes([uint32](0x400000 + $entry))); Add-Code 0xC3  # go to the game's start
    $section = New-Object byte[] 0x56000
    $code.ToArray().CopyTo($section, 0x2ED)
    $s = $opt + [BitConverter]::ToUInt16($b, $pe + 20) + 40 * $count
    [Text.Encoding]::ASCII.GetBytes('.bind').CopyTo($b, $s)
    Set-U32 $b ($s + 8) 0x56000; Set-U32 $b ($s + 12) 0x4E5000; Set-U32 $b ($s + 16) 0x56000; Set-U32 $b ($s + 20) $b.Length; Set-U32 $b ($s + 36) ([uint32]3758096480)
    [BitConverter]::GetBytes([uint16]($count + 1)).CopyTo($b, $pe + 6)
    Set-U32 $b ($opt + 16) 0x4E52ED; Set-U32 $b ($opt + 56) 0x53B000
    , ($b + $section)
}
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
