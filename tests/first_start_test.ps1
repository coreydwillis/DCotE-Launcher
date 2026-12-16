# The first game start after the setup writes Engine\dinput8.dll and Engine\scripts\CoCHD.asi (#184).
#   first_start_test.ps1 [-Setup <DCoTE_Launcher_..._Windows_Setup.exe>]
# Installs the setup over a stand-in game (tests\first_start_stub.c, a 32-bit program that imports dinput8.dll as
# the game does), updates it, and starts the stand-in right after each setup run, in the ways the launcher and the
# player start the game. Each start has to load CoCHD.asi, which reads and deletes Engine\multiplayer-session.txt.
# Needs Visual Studio's C++ tools (x86), as build.ps1 does.
param([string]$Setup)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (-not $Setup) { $Setup = (Get-Item "$root\out\release\DCoTE_Launcher_*_Windows_Setup.exe" | Select-Object -First 1).FullName }
$work = Join-Path $env:TEMP 'dcote-first-start'
if (Test-Path $work) { Remove-Item -Recurse -Force $work }
$game = Join-Path $work 'game'
$engine = Join-Path $game 'Engine'
$obj = Join-Path $work 'obj'
New-Item -ItemType Directory -Force $engine, $obj | Out-Null
$script:fails = 0
function Check($ok, $what) { if ($ok) { "PASS  $what" } else { $script:fails++; "FAIL  $what" } }

# the stand-in carries the code patterns that the setup's check looks for, as platforms\tools\make_demo_game.py does
$info = Get-Content "$root\platforms\shared\game.json" -Raw | ConvertFrom-Json
$bytes = New-Object System.Collections.Generic.List[string]
foreach ($group in $info.signatures.PSObject.Properties) {
    foreach ($pattern in $group.Value) {
        foreach ($b in $pattern.Split(' ')) { $bytes.Add($(if ($b -eq '??') { '0x90' } else { '0x' + $b })) }
        $bytes.Add('0xCC')
    }
}
Set-Content "$obj\first_start_sigs.h" ("static const unsigned char stub_sigs[] = {" + ($bytes -join ',') + "};") -Encoding ASCII
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
$vcvars = Join-Path $vs 'VC\Auxiliary\Build\vcvars32.bat'
cmd /c "call `"$vcvars`" >nul 2>nul && cd /d `"$obj`" && cl /nologo /W3 /O1 /MT /I`"$obj`" `"$root\tests\first_start_stub.c`" /FeCoCMainWin32.exe /link /SUBSYSTEM:WINDOWS"
if ($LASTEXITCODE) { throw 'the stand-in game did not build' }
Copy-Item "$obj\CoCMainWin32.exe" "$engine\CoCMainWin32.exe"
Copy-Item "$obj\CoCMainWin32.exe" "$engine\CoCDCoTELauncher.exe"     # GOG's launcher, which the setup backs up
Set-Content "$engine\fmodex.dll" 'stand-in' -Encoding ASCII

$setupLog = Join-Path $env:TEMP 'DCotELauncher_Setup.log'
function Install {
    $p = Start-Process $Setup -ArgumentList '/install', '/silent', "/dir=`"$game`"", '/nodesktop', '/nostartmenu' -Wait -PassThru
    if ($p.ExitCode) { Get-Content $setupLog -ErrorAction SilentlyContinue; throw "the setup failed ($($p.ExitCode))" }
}

$exe = Join-Path $engine 'CoCMainWin32.exe'
$session = Join-Path $engine 'multiplayer-session.txt'
$report = Join-Path $engine 'stub-report.txt'
# starts the stand-in as the launcher (direct: Host and Join; shell: Play) or the player (explorer) does
function Start-Game([string]$how, [string]$layer) {
    Remove-Item $report -ErrorAction SilentlyContinue
    Set-Content $session "role=host`nport=27100`nname=Test`nlevel=01_HOUSE`ncreated=0`n" -Encoding ASCII -NoNewline
    $watch = [Diagnostics.Stopwatch]::StartNew()
    if ($how -eq 'explorer') {
        Start-Process "$env:windir\explorer.exe" "`"$exe`""
    } else {
        $psi = New-Object Diagnostics.ProcessStartInfo $exe
        $psi.WorkingDirectory = $engine
        $psi.UseShellExecute = ($how -eq 'shell')
        if ($layer) { $psi.EnvironmentVariables['__COMPAT_LAYER'] = $layer }
        $p = [Diagnostics.Process]::Start($psi)
        if (-not $p.WaitForExit(30000)) { $p.Kill(); throw 'the stand-in did not exit' }
    }
    while (-not (Test-Path $report) -and $watch.ElapsedMilliseconds -lt 30000) { Start-Sleep -Milliseconds 100 }
    Start-Sleep -Milliseconds 300
    $values = @{}
    if (Test-Path $report) {
        foreach ($line in Get-Content $report) { $k, $v = $line.Split('=', 2); $values[$k] = $v }
    }
    [pscustomobject]@{ How = $how; Hook = $values['hook']; Input = $values['dinput8']; Started = $values['started']; Taken = -not (Test-Path $session) }
}
function Try-Start([string]$what, [string]$how) {
    $r = Start-Game $how
    "      dinput8.dll: $($r.Input)"
    "      CoCHD.asi:   $($r.Hook), fixes started: $($r.Started)"
    Check ($r.Hook -and $r.Hook -ne 'not loaded' -and $r.Taken) "$what, $how start: CoCHD.asi loaded and read the session"
    Check ($r.Started -eq 'yes') "$what, $how start: CoCHD.asi marked its fixes as started, for the launcher's check"
}

"== install, then start at once"
Install
Try-Start 'after the install' 'direct'
foreach ($how in 'direct', 'direct', 'direct', 'shell', 'explorer') {
    "== update, then start at once"
    Install
    Try-Start 'after an update' $how
}
"== update, then start 10 seconds later"
Install
Start-Sleep 10
Try-Start 'after an update and a wait' 'direct'
"== the same game again"
Try-Start 'a second start' 'direct'

# Windows compatibility layers put shims between the game and KERNEL32, through __COMPAT_LAYER (which a program
# inherits from the one that starts it) or the exe's entry under AppCompatFlags\Layers. Which of them stop CoCHD.asi?
"== compatibility layers (a look, not a check)"
foreach ($layer in 'Installer', 'RunAsInvoker', 'WinXPSP3', 'Win7RTM', 'HighDpiAware', 'DisableThemes', '640X480') {
    try { $r = Start-Game 'direct' $layer } catch { "      __COMPAT_LAYER=$($layer): $($_.Exception.Message)"; continue }
    "      __COMPAT_LAYER=$($layer): CoCHD.asi $(if ($r.Hook -and $r.Hook -ne 'not loaded') { 'loaded' } else { 'NOT loaded' }), session $(if ($r.Taken) { 'read' } else { 'not read' })"
}
$layers = 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers'
New-Item $layers -Force | Out-Null
foreach ($layer in '~ WINXPSP3', '~ RUNASADMIN', '~ HIGHDPIAWARE') {
    New-ItemProperty $layers -Name $exe -Value $layer -PropertyType String -Force | Out-Null
    try { $r = Start-Game 'direct' } catch { "      Layers=$($layer): $($_.Exception.Message)"; continue }
    "      Layers=$($layer): CoCHD.asi $(if ($r.Hook -and $r.Hook -ne 'not loaded') { 'loaded' } else { 'NOT loaded' }), session $(if ($r.Taken) { 'read' } else { 'not read' })"
}
Remove-ItemProperty $layers -Name $exe -ErrorAction SilentlyContinue
Remove-Item "$engine\multiplayer-session.txt" -ErrorAction SilentlyContinue

if ($script:fails) { "$script:fails failed"; exit 1 }
"all passed"
