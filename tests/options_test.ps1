# Offline tests for the game's options: the hook's key table reader and the launcher's subtitle option.
#   options_test.ps1 [-Options <a Configuration.Data to read as well; it isn't changed>]
# Build first. The options files used here are made up.
param([string]$Options)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$obj = Join-Path $root 'out\obj'
$script:fails = 0
function Check($ok, $what) { if ($ok) { "PASS  $what" } else { $script:fails++; "FAIL  $what" } }

$vc = Get-ChildItem 'C:\Program Files*\Microsoft Visual Studio\*\*\VC\Auxiliary\Build\vcvars32.bat' | Select-Object -First 1
cmd /c "call `"$($vc.FullName)`" >nul 2>nul && cd /d `"$obj`" && cl /nologo /W3 /WX /D_CRT_SECURE_NO_WARNINGS `"$PSScriptRoot\key_bindings_test.c`" /Fe:key_bindings_test.exe >nul"
if ($LASTEXITCODE) { throw 'build failed' }
if ($Options) { & "$obj\key_bindings_test.exe" $Options } else { & "$obj\key_bindings_test.exe" }
if ($LASTEXITCODE) { $script:fails++ }

# the launcher's own classes, from a copy in memory so the exe isn't locked
$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$obj\DCotELauncher.exe"))
$any = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$type = $asm.GetType('CoCHD.GameOptions')
$parse = $type.GetMethod('Parse', $any)
$subtitles = $type.GetProperty('Subtitles', $any)
$dataField = $type.GetField('data', $any)
$on = $asm.GetType('CoCHD.PatchSettings').GetMethods($any) | Where-Object { $_.Name -eq 'SubtitlesOn' -and $_.GetParameters().Count -eq 2 }

function New-OptionsFile([int]$Value, [switch]$NoBlock) {
    $ids = 400, 401, 402, 403, 410, 408, 526, 596, 416, 417, 595, 418
    $b = New-Object byte[] (0x1AA + 17 * $ids.Count)
    [BitConverter]::GetBytes([int]$b.Length).CopyTo($b, 0)
    [BitConverter]::GetBytes([uint32]2271560481).CopyTo($b, 4)
    if (-not $NoBlock) { $b[0x24] = 0x2A; $b[0x59] = 0x2A }
    [BitConverter]::GetBytes($Value).CopyTo($b, 0x45)
    for ($i = 0; $i -lt $ids.Count; $i++) {
        $at = 0x1AA + 17 * $i
        [BitConverter]::GetBytes($i).CopyTo($b, $at)
        $b[$at + 4] = 1
        [BitConverter]::GetBytes([int]$ids[$i]).CopyTo($b, $at + 13)
    }
    , $b
}
function Read-Options([byte[]]$Bytes) { $parse.Invoke($null, [object[]](, $Bytes)) }

$file = New-OptionsFile 1
$before = [byte[]]$file.Clone()
$o = Read-Options $file
Check ($subtitles.GetValue($o, $null) -eq $true) 'subtitles on are read'
$subtitles.SetValue($o, $false, $null)
$after = $dataField.GetValue($o)
$changed = @(0..($before.Length - 1) | Where-Object { $before[$_] -ne $after[$_] })
Check ($changed.Count -eq 1 -and $changed[0] -eq 0x45 -and $after[0x45] -eq 0) 'turning subtitles off changes only that option'
Check ($subtitles.GetValue((Read-Options $after), $null) -eq $false) 'subtitles off are read'
$subtitles.SetValue($o, $true, $null)
Check ($dataField.GetValue($o)[0x45] -eq 1) 'subtitles can be turned on again'

$odd = Read-Options (New-OptionsFile 1 -NoBlock)
$subtitles.SetValue($odd, $false, $null)
Check ($null -eq $subtitles.GetValue($odd, $null) -and $dataField.GetValue($odd)[0x45] -eq 1) 'a file with an unknown layout is left alone'

# registry value, option in the file -> shown in the launcher
foreach ($case in @(1, $false, $true), @(2, $true, $true), @(2, $false, $false), @(0, $true, $true), @(2, $null, $false), @($null, $false, $false), @($null, $null, $true)) {
    $got = $on.Invoke($null, [object[]]($case[0], $case[1]))
    Check ($got -eq $case[2]) "registry '$($case[0])', options '$($case[1])': $($case[2])"
}
if ($Options) {
    "      given file: subtitles $($subtitles.GetValue((Read-Options ([IO.File]::ReadAllBytes($Options))), $null))"
}
"== $(if ($script:fails) { "$($script:fails) FAILED" } else { 'ALL PASSED' })"
exit $script:fails
