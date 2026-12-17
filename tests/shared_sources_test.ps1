# The launcher and dcotemod.exe must read mod packs the same way: ModPacks.cs and MiniJson.cs are copies of DCoTE-mods' files.
#   shared_sources_test.ps1 [-Mods <folder of DCoTE-mods>]   without it, the files are read from GitHub
param([string]$Mods, [string]$Recomp)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$fails = 0
# GitHub sometimes refuses a request for a moment: try again
function Get-Web([string]$url) {
    foreach ($try in 1..4) {
        try { return (Invoke-WebRequest $url -UseBasicParsing).Content }
        catch { if ($try -eq 4) { throw }; Start-Sleep -Seconds (5 * $try) }
    }
}
function Get-Code([string]$text) { ($text -replace "`r", '').TrimStart([char]0xFEFF).TrimEnd() }
foreach ($name in 'ModPacks.cs', 'MiniJson.cs') {
    # a copy here can start with lines that say where it comes from
    $here = (Get-Code ([IO.File]::ReadAllText("$root/src/common/$name"))) -replace '^// Copied unchanged[^\n]*\n(//[^\n]*\n)?', ''
    $there = if ($Mods) { [IO.File]::ReadAllText([IO.Path]::GetFullPath("$Mods/src/shared/$name")) }
             else { Get-Web "https://raw.githubusercontent.com/coreydwillis/DCoTE-mods/main/src/shared/$name" }
    if ($here -ceq (Get-Code $there)) { "PASS  $name matches DCoTE-mods" } else { $fails++; "FAIL  $name differs from DCoTE-mods. Change it there first, then copy it here." }
}
# the multiplayer code is the same in the Windows game hook and in DCotE Recomp (macOS, Linux)
#   -Recomp <folder of DCotE-Recomp>   without it, read the runtime's pinned source from GitHub
$macPin = Get-Content "$root/platforms/macos/recomp.json" -Raw | ConvertFrom-Json
$linuxPin = Get-Content "$root/platforms/linux/recomp.json" -Raw | ConvertFrom-Json
if ($macPin.commit -ne $linuxPin.commit) { throw 'The macOS and Linux runtimes must use the same Recomp source.' }
$recompRef = if ($macPin.commit) { $macPin.commit } else { 'main' }
foreach ($name in 'mp_net.h', 'mp_game.h') {
    $here = Get-Code ([IO.File]::ReadAllText("$root/src/multiplayer/$name"))
    $there = if ($Recomp) { [IO.File]::ReadAllText([IO.Path]::GetFullPath("$Recomp/CoC-Recomp/$name")) }
             else { Get-Web "https://raw.githubusercontent.com/coreydwillis/DCotE-Recomp/$recompRef/CoC-Recomp/$name" }
    if ($here -ceq (Get-Code $there)) { "PASS  $name matches DCotE-Recomp" } else { $fails++; "FAIL  $name differs from DCotE-Recomp. Change both together." }
}
# the three launchers' pre-Join host check must send the same protocol version as mp_net.h
$mpNet = [IO.File]::ReadAllText("$root/src/multiplayer/mp_net.h")
if ($mpNet -notmatch '(?m)^#define\s+MP_VERSION\s+(\d+)\b') { throw 'MP_VERSION not found in src/multiplayer/mp_net.h' }
$mpVersion = $Matches[1]
foreach ($check in @(
    @{ Path = 'src/launcher/MultiplayerPage.cs'; Pattern = '\bMultiplayerProtocol\s*=\s*(\d+)\b' },
    @{ Path = 'platforms/linux/dcote_launcher/core/tools.py'; Pattern = '\bMULTIPLAYER_PROTOCOL\s*=\s*(\d+)\b' },
    @{ Path = 'platforms/macos/Sources/LauncherCore/HostCheck.swift'; Pattern = '\bprotocolVersion\s*:\s*UInt8\s*=\s*(\d+)\b' }
)) {
    $text = [IO.File]::ReadAllText("$root/$($check.Path)")
    $got = if ($text -match $check.Pattern) { $Matches[1] } else { 'missing' }
    if ($got -ceq $mpVersion) { "PASS  $($check.Path) matches MP_VERSION ($mpVersion)" }
    else { $fails++; "FAIL  $($check.Path) has protocol $got, expected MP_VERSION $mpVersion." }
}
exit $fails
