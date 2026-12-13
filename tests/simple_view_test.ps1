# The KISS switch: what it hides, that switching back restores the pages, and that hidden settings keep their values.
#   powershell -ExecutionPolicy Bypass -File tests\simple_view_test.ps1 -GameCopy <copy of the game>
# Build first. The window is built but never shown. Only CoCHD.ini in the copy is written, and put back afterward.
param([Parameter(Mandatory = $true)][string]$GameCopy)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$script:fails = 0
function Check($ok, $what) { if ($ok) { "PASS  $what" } else { $script:fails++; "FAIL  $what" } }
Add-Type -AssemblyName System.Windows.Forms
$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root\out\obj\DCotELauncher.exe"))
$any = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$type = $asm.GetType('CoCHD.LauncherForm')
function Field($form, [string]$name) { , $type.GetField($name, $any).GetValue($form) }
function Call($form, [string]$name, [object[]]$with = @()) { , $type.GetMethod($name, $any).Invoke($form, [object[]]@($with | ForEach-Object { $_.psobject.BaseObject })) }
function New-Form { , [Activator]::CreateInstance($type, $any, $null, @($GameCopy), $null) }
function Cards($form) { @(foreach ($p in Field $form 'pages') { foreach ($c in $p.Controls) { '{0},{1},{2}' -f $c.Left, $c.Top, $c.Height } }) -join ' ' }
function Shown($form) { $n = Field $form 'pageSnapshotNames'; @(0..($n.Count - 1) | Where-Object { Call $form 'PageShown' @($_) } | ForEach-Object { $n[$_] }) -join ' ' }

$ini = "$GameCopy\Engine\scripts\CoCHD.ini"
if (-not (Test-Path $ini)) { throw "$ini is missing. Use a copy with the launcher's files." }
$was = [IO.File]::ReadAllBytes($ini)
try {
    $f = New-Form
    $switch = Field $f 'chkSimple'
    Check ($switch.Word -eq 'KISS') 'the switch label is KISS'
    Check ((Field $f 'kissTooltip').GetToolTip($switch) -eq 'Keep It Simple Stupid') 'hover text spells out KISS'
    Check (-not $switch.Checked) 'off by default'
    (Field $f 'chkVSync').Checked = -not (Field $f 'chkVSync').Checked
    $vsync = (Field $f 'chkVSync').Checked
    $full = Cards $f; $all = Shown $f
    $switch.Checked = $true
    Check ((Shown $f) -eq 'display compatibility sound mouse-keyboard controller game accessibility settings about') 'extra pages are hidden'
    Check ((Cards $f) -ne $full) 'the cards left move together'
    Check ((Call $f 'PageAfter' @(0, 1)) -eq 3 -and (Call $f 'PageAfter' @(0, -1)) -eq 12) 'a controller skips hidden pages'
    Check ([IO.File]::ReadAllText($ini) -match '(?m)^Simple=1') 'the choice is saved'
    $g = New-Form
    Check ((Field $g 'chkSimple').Checked) 'and remembered'
    $g.Dispose()
    $switch.Checked = $false
    Check ((Cards $f) -eq $full -and (Shown $f) -eq $all) 'switching back restores every page'
    Check ((Field $f 'chkVSync').Checked -eq $vsync) 'a hidden setting keeps its value'
    Call $f 'ShowPage' @(9) | Out-Null
    $switch.Checked = $true
    Check ((Field $f 'page') -eq 0) 'leaving a hidden page goes to Display'
    $switch.Checked = $false
    # Apply with a custom size that can't be read
    Call $f 'ShowPage' @(5) | Out-Null
    (Field $f 'chkCustomRes').Checked = $true
    (Field $f 'tbResolution').Text = '19 by 10'
    $before = [IO.File]::ReadAllText($ini)
    Check (-not (Call $f 'SaveAll')[0] -and [IO.File]::ReadAllText($ini) -ceq $before) "an unreadable custom resolution isn't saved"
    Check ((Field $f 'page') -eq 0) 'and the Display page opens'
    $f.Dispose()

    # the Accessibility page with the keyboard only: Tab reaches each control, and the arrow keys change it
    $f = New-Form
    Call $f 'ShowPage' @(8) | Out-Null
    $page = (Field $f 'pages')[8]
    $controls = [Collections.Generic.List[object]]::new(); $next = $null
    while ($next = $page.GetNextControl($next, $true)) { if ($next.TabStop -and $next.Enabled -and $next.GetType().Name -match '^Fluent(Slider|Combo|Check)$') { $controls.Add($next) } }
    function Read-Control($c) { switch ($c.GetType().Name) { 'FluentSlider' { $c.Value } 'FluentCombo' { $c.SelectedIndex } 'FluentCheck' { $c.Checked } } }
    $stuck = foreach ($c in $controls) {
        $from = Read-Control $c
        foreach ($key in 'Left', 'Right', 'Right') {
            $c.GetType().GetMethod('OnKeyDown', $any).Invoke($c, @(, [Windows.Forms.KeyEventArgs]::new([Windows.Forms.Keys]$key))) | Out-Null
            if ((Read-Control $c) -ne $from) { break }
        }
        if ((Read-Control $c) -eq $from) { $c.GetType().Name }
    }
    Check ($controls.Count -ge 7 -and -not $stuck) "the keyboard changes every accessibility option ($($controls.Count)) $stuck"
    Call $f 'TakeAccessibility' | Out-Null
    $s = Field $f 's'
    $s.GetType().GetMethod('SaveIni', $any).Invoke($s, @()) | Out-Null
    $names = 'SubtitleColor', 'SubtitleSize', 'SubtitleBackground', 'ScreenShake', 'Flashes', 'ViewDistortion', 'ControlDrift'
    $set = ($names | ForEach-Object { $s.GetType().GetField($_, $any).GetValue($s) }) -join ' '
    $g = New-Form; $s = Field $g 's'
    Check ((($names | ForEach-Object { $s.GetType().GetField($_, $any).GetValue($s) }) -join ' ') -eq $set) "and they are the same the next time ($set)"
    $g.Dispose(); $f.Dispose()
}
finally { [IO.File]::WriteAllBytes($ini, $was) }
if ($script:fails) { "$($script:fails) FAILED"; exit 1 } else { 'all passed' }
