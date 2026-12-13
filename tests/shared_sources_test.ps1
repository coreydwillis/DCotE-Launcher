# The launcher and dcotemod.exe must read mod packs the same way: ModPacks.cs and MiniJson.cs are copies of DCoTE-mods' files.
#   shared_sources_test.ps1 [-Mods <folder of DCoTE-mods>]   without it, the files are read from GitHub
param([string]$Mods)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$fails = 0
function Get-Code([string]$text) { ($text -replace "`r", '').TrimStart([char]0xFEFF).TrimEnd() }
foreach ($name in 'ModPacks.cs', 'MiniJson.cs') {
    # a copy here can start with lines that say where it comes from
    $here = (Get-Code ([IO.File]::ReadAllText("$root/src/common/$name"))) -replace '^// Copied unchanged[^\n]*\n(//[^\n]*\n)?', ''
    $there = if ($Mods) { [IO.File]::ReadAllText([IO.Path]::GetFullPath("$Mods/src/shared/$name")) }
             else { (Invoke-WebRequest "https://raw.githubusercontent.com/coreydwillis/DCoTE-mods/main/src/shared/$name" -UseBasicParsing).Content }
    if ($here -ceq (Get-Code $there)) { "PASS  $name matches DCoTE-mods" } else { $fails++; "FAIL  $name differs from DCoTE-mods. Change it there first, then copy it here." }
}
exit $fails
