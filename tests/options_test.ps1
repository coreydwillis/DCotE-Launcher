# Offline tests: the hook's key table reader, the launcher's subtitle option, and Reset all settings.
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

# the game saves its options while the launcher is open: only the launcher's own changes are written over them
$merge = $type.GetMethod('MergeInto', $any)
function Merge-Options($Options, [byte[]]$Current) { $a = New-Object object[] 1; $a[0] = $Current.PSObject.BaseObject; $merge.Invoke($Options, $a) }
$invert = $type.GetProperty('InvertMouse', $any)
$getKey = $type.GetMethod('Get', $any); $setKey = $type.GetMethod('Set', $any)
$keyType = $asm.GetType('CoCHD.GameKey')
$fwd, $back = $type.GetField('Actions', $any).GetValue($null)[0, 1]
$open = Read-Options (New-OptionsFile 1)
[byte[]]$inGame = New-OptionsFile 0
$inGame[0x31] = 7                       # a value the launcher doesn't know
$inGame[0x1AA + 17 + 5] = 0x2D          # Backwards bound in the game
$setKey.Invoke($open, [object[]]($fwd, $keyType.GetMethod('Key', $any).Invoke($null, [object[]](, 0x11)))) | Out-Null
$merged = (Merge-Options $open $inGame)
$bytes = $dataField.GetValue($merged)
Check ($bytes[0x31] -eq 7 -and $subtitles.GetValue($merged, $null) -eq $false -and $getKey.Invoke($merged, [object[]](, $back)).Code -eq 0x2D) 'options changed in the game stay'
Check ($getKey.Invoke($merged, [object[]](, $fwd)).Code -eq 0x11) "the launcher's change is added"
$invert.SetValue($open, $true, $null)
Check ($invert.GetValue((Merge-Options $open $inGame), $null)) 'a changed switch is written'
$type.GetMethod('WriteAll', $any).Invoke($open, $null) | Out-Null
Check ($subtitles.GetValue((Merge-Options $open $inGame), $null) -eq $true) 'a reset writes every value'

# registry value, option in the file -> shown in the launcher
foreach ($case in @(1, $false, $true), @(2, $true, $true), @(2, $false, $false), @(0, $true, $true), @(2, $null, $false), @($null, $false, $false), @($null, $null, $true)) {
    $got = $on.Invoke($null, [object[]]($case[0], $case[1]))
    Check ($got -eq $case[2]) "registry '$($case[0])', options '$($case[1])': $($case[2])"
}
# the hook's built-in defaults and the launcher's two layouts must agree
$layouts = foreach ($name in 'OriginalLayout', 'ModernLayout') { , $type.GetMethod($name, $any).Invoke($null, $null) }
$actions = $type.GetField('Actions', $any).GetValue($null)
$header = Get-Content "$root\src\asi\key_bindings.h" -Raw
$hook = @([regex]::Matches($header, '\{ (\d+), (0x\w+), (0x\w+) \}') | ForEach-Object { '{0} {1} {2}' -f $_.Groups[1].Value, [int]$_.Groups[2].Value, [int]$_.Groups[3].Value } | Sort-Object)
$launcher = @(foreach ($a in $actions) {
    $from = $layouts[0][$a.Id]; $to = $layouts[1][$a.Id]
    if (-not $from.Equals($to)) { '{0} {1} {2}' -f $a.TextIds[0], $from.Code, $to.Code }
}) | Sort-Object
Check ($hook.Count -eq 5 -and "$hook" -eq "$launcher") "the hook and the launcher have the same Modern layout"

# Reset all settings: the defaults in the code are the shipped CoCHD.ini's, and the rewrite keeps only [Launcher]
$ps = $asm.GetType('CoCHD.PatchSettings')
$game = [IO.Path]::Combine([IO.Path]::GetTempPath(), 'cochd-reset-' + [guid]::NewGuid().ToString('N'))
$ini = [IO.Path]::Combine($game, 'Engine\scripts\CoCHD.ini')
New-Item -ItemType Directory (Split-Path $ini) | Out-Null
try {
    $shipped = [IO.File]::ReadAllLines("$root\payload\Engine\scripts\CoCHD.ini")
    [IO.File]::WriteAllLines($ini, $shipped)
    $loaded = $ps.GetMethod('Load', $any).Invoke($null, [object[]](, $game))
    $defaults = $ps.GetMethod('Defaults', $any).Invoke($null, [object[]]($game, 'Deutsch', [string[]]$shipped))
    # these come from the registry, the videos, and the exe
    $elsewhere = 'Dir', 'Msaa', 'Subtitles', 'Language', 'SkippedIntros', 'LargeAddressAware', 'EnabledCheats'
    $fields = $ps.GetFields([Reflection.BindingFlags]'Instance,Public') | Where-Object { $elsewhere -notcontains $_.Name }
    $wrong = @($fields | Where-Object { "$($_.GetValue($loaded))" -ne "$($_.GetValue($defaults))" } | ForEach-Object Name)
    Check ($fields.Count -gt 25 -and $wrong.Count -eq 0) "defaults match the shipped CoCHD.ini ($($fields.Count) settings) $wrong"
    Check ($defaults.Language -eq 'Deutsch' -and $defaults.EnabledCheats.Count -eq 0 -and $defaults.LargeAddressAware) 'language kept, cheats off, Large Address Aware on'

    [IO.File]::WriteAllLines($ini, [string[]](($shipped -replace '^RumbleStrength=.*', 'RumbleStrength=0.3' -replace '^GodMode=0', 'GodMode=1') + '', '[Launcher]', 'Language=de', 'CheckUpdates=0'))
    $doc = $asm.GetType('CoCHD.IniDoc')
    $new = $doc.GetMethod('Replace', $any).Invoke($null, [object[]]($ini, [string[]]$shipped, 'Launcher'))
    $doc.GetMethod('Save', $any).Invoke($new, $null) | Out-Null
    $text = [IO.File]::ReadAllLines($ini)
    Check (($text -contains 'RumbleStrength=1.0') -and ($text -contains 'GodMode=0')) 'values that only the file has are reset'
    Check (($text -contains 'Language=de') -and ($text -contains 'CheckUpdates=0') -and @($text -eq '[Launcher]').Count -eq 1) "the launcher's own section is kept"

    $hand = $shipped -replace '^Mode=sens', 'Mode=cm360' -replace '^Sens=.*', 'Sens=2.37' -replace '^FPSLimit=.*', 'FPSLimit=30' -replace '^FrameIndependent=.*', 'FrameIndependent=0' -replace '^BodyFadeSeconds=.*', 'BodyFadeSeconds=120'
    $values = $ps.GetMethod('SaveIni', $any)
    [IO.File]::WriteAllLines($ini, [string[]]$hand)
    $s = $ps.GetMethod('Load', $any).Invoke($null, [object[]](, $game))
    $s.Sens = 2.4                       # the slider's rounding
    $ps.GetMethod('MarkShown', $any).Invoke($s, $null) | Out-Null
    $s.FilmGrain = $false
    $values.Invoke($s, $null) | Out-Null
    $text = [IO.File]::ReadAllLines($ini)
    $kept = 'Mode=cm360', 'Sens=2.37', 'FPSLimit=30', 'FrameIndependent=0', 'BodyFadeSeconds=120' | Where-Object { $text -notcontains $_ }
    Check (-not $kept -and $text -contains 'FilmGrain=0') "values edited by hand stay when something else changes $kept"
    $s.Sens = 3.0
    $values.Invoke($s, $null) | Out-Null
    $text = [IO.File]::ReadAllLines($ini)
    Check ($text -contains 'Sens=3.00' -and $text -contains 'Mode=sens' -and $text -contains 'FPSLimit=30') 'a changed control is written'
    [IO.File]::WriteAllLines($ini, [string[]]($shipped -replace '^FPSLimit=.*', 'FPSLimit=999' | Where-Object { $_ -notlike 'LampGlow=*' }))
    $values.Invoke($s, $null) | Out-Null
    $text = [IO.File]::ReadAllLines($ini)
    Check ($text -contains 'FPSLimit=240' -and $text -contains 'LampGlow=1') 'missing values are added, and more than 240 fps is corrected'
    $s.FrameRate = 120
    $values.Invoke($s, $null) | Out-Null
    Check ([IO.File]::ReadAllLines($ini) -contains 'FPSLimit=120') 'a higher frame rate is written'
    $s.FrameRate = 30
    $values.Invoke($s, $null) | Out-Null
    $loaded = $ps.GetMethod('Load', $any).Invoke($null, [object[]](, $game))
    Check ($loaded.FrameRate -eq 30) 'the 30 FPS cap persists after reloading'
    Check ($defaults.FrameRate -eq 60) 'the default remains 60 FPS'

    [IO.File]::WriteAllLines($ini, [string[]]($shipped | Where-Object { $_ -notlike 'LoadingScreenTime=*' }))
    $loaded = $ps.GetMethod('Load', $any).Invoke($null, [object[]](, $game))
    Check ($defaults.LoadingScreenTime -eq 10 -and $loaded.LoadingScreenTime -eq 10) 'new and missing loading screen settings default to ten seconds'
    [IO.File]::WriteAllLines($ini, [string[]]($shipped -replace '^LoadingScreenTime=.*', 'LoadingScreenTime=0'))
    $loaded = $ps.GetMethod('Load', $any).Invoke($null, [object[]](, $game))
    Check ($loaded.LoadingScreenTime -eq 0) 'an explicit Game Original loading screen setting is kept'

    $stream = $asm.GetManifestResourceStream('CoCHD.ini')
    Check ($stream -and $stream.Length -eq (Get-Item "$root\payload\Engine\scripts\CoCHD.ini").Length) 'the launcher contains the shipped CoCHD.ini'
} finally { Remove-Item $game -Recurse -Force }

if ($Options) {
    "      given file: subtitles $($subtitles.GetValue((Read-Options ([IO.File]::ReadAllBytes($Options))), $null))"
}
# the Accessibility page's values: read with limits, written back, and kept
$acc = Join-Path $env:TEMP 'cochd_accessibility_test'
New-Item "$acc\Engine\scripts" -ItemType Directory -Force | Out-Null
try {
    [IO.File]::WriteAllLines("$acc\Engine\scripts\CoCHD.ini", [string[]]('[Accessibility]', 'SubtitleColor=ffe14d', 'SubtitleSize=150', 'SubtitleBackground=0', 'ScreenShake=40', 'Flashes=-3', 'ViewDistortion=900'))
    $settings = $asm.GetType('CoCHD.PatchSettings')
    $one = $settings.GetMethod('Load', $any).Invoke($null, [object[]]@([string]$acc))
    $got = ('SubtitleColor', 'SubtitleSize', 'SubtitleBackground', 'ScreenShake', 'Flashes', 'ViewDistortion', 'ControlDrift' | ForEach-Object { $settings.GetField($_, $any).GetValue($one) }) -join ' '
    Check ($got -eq 'FFE14D 150 0 40 0 100 100') "accessibility values are read and limited ($got)"
    $size = $settings.GetField('SubtitleSize', $any)
    $size.SetValue($one, 60)
    $settings.GetMethod('SaveIni', $any).Invoke($one, @())
    Check ($size.GetValue($settings.GetMethod('Load', $any).Invoke($null, [object[]]@([string]$acc))) -eq 60) 'subtitles smaller than 100% are kept'
    $text = [IO.File]::ReadAllText("$acc\Engine\scripts\CoCHD.ini")
    Check ($text -match 'SubtitleColor=FFE14D' -and $text -match 'ScreenShake=40' -and $text -match 'ControlDrift=100') 'and written back'
}
finally { Remove-Item $acc -Recurse -Force }

# padding a settings XML: no line too long for the game's 1024 bytes, no empty line (the game stops reading there)
$fit = $asm.GetType('CoCHD.SettingsXml'); if (-not $fit) { $fit = $asm.GetTypes() | Where-Object { $_.Name -eq 'SettingsXml' } }
$fit = $fit.GetMethod('Fit', $any)
$text = $fit.Invoke($null, [object[]]('settings', "<DCoTESettings>`n`n`n<A>1</A>`r`n</DCoTESettings>`r`n", 5000))
$lines = $text -split "`n"
Check ($text.Length -eq 5000 -and -not ($lines | Where-Object { $_.Length -gt 1000 }) -and -not ($lines[0..($lines.Count - 2)] -eq '')) 'a shortened settings XML has no line that crashes the game'
Check ($fit.Invoke($null, [object[]]('settings', $text, 5000)) -ceq $text) 'and stays the same when it is written again'
$longer = $fit.Invoke($null, [object[]]('settings', $text.Replace('<A>1</A>', '<A>' + '1' * 100 + '</A>'), 5000))
Check ($longer.Length -eq 5000) 'the padding makes room for longer values'
$refused = try { $fit.Invoke($null, [object[]]('settings', $text.Replace('<A>1</A>', '<A>' + '1' * 128 + '</A>'), 5000)); $false } catch { $_.Exception.GetBaseException().Message -match 'would crash the game' }
Check ($refused -eq $true) 'a value of 128 characters, which stops the game, is refused'
$stripped = $fit.Invoke($null, [object[]]('settings', "<A>`n<!-- $('x' * 300) -->`n<B>1</B>`n</A>`n", 100))
Check ($stripped.Length -eq 100 -and $stripped -notmatch "`n`n" -and $stripped.Contains('<B>1</B>')) 'a removed comment leaves no empty line'

# a custom resolution that can't be read isn't taken for Automatic
$custom = $asm.GetType('CoCHD.PatchSettings').GetMethod('TryParseCustom', $any)
$bad = '', 'abc', '320', '0x0', '1920x', '99999x1' | Where-Object { $custom.Invoke($null, [object[]]([string]$_, $null)) }
Check (-not $bad -and $custom.Invoke($null, [object[]]([string]"1920x1080", $null))) "unreadable custom sizes are refused $bad"

"== $(if ($script:fails) { "$($script:fails) FAILED" } else { 'ALL PASSED' })"
exit $script:fails
