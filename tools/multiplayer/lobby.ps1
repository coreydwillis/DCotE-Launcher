# This is an explicitly launched development UI, separate from the production launcher.
param([ValidateSet('Host', 'Join')][string]$Seat, [switch]$ValidateOnly)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot)
$fixture = Join-Path $root 'out/multiplayer-prototype'
$stockHash = 'F562E71E050565775F3BCF0DDBCEC07FDAC0DEDA4491EF98C956437AB61B13FE'
$processes = @{}

foreach ($number in 1,2) {
    $dir = Join-Path $fixture "seat-$number"
    if (-not (Test-Path -LiteralPath "$dir/game/Engine/scripts/DCoTEMovement.asi") -or
        -not (Test-Path -LiteralPath "$dir/game/mods/Scripts/01_house.bat") -or
        -not (Test-Path -LiteralPath "$dir/profile" -PathType Container) -or
        (Get-FileHash -LiteralPath "$dir/game/Engine/CoCMainWin32.exe").Hash -ne $stockHash) {
        throw 'Prepare the isolated prototype with prepare.ps1 first.'
    }
    $intro = Get-ChildItem -LiteralPath "$dir/game" -Recurse -File -Filter '*.wmv' |
        Where-Object Name -Match '^(beth_logo|hf_logo|cocdcote_logo.*|legal.*|warning.*)\.wmv$' |
        Select-Object -First 1
    if ($intro) { throw "Seat $number still contains the opening video $($intro.Name). Prepare a fresh fixture." }
}
if ($ValidateOnly) {
    'PASS both isolated prototype seats are ready and contain no opening logos or intro videos'
    return
}

function Open-Seat([int]$Number) {
    $dir = Join-Path $fixture "seat-$Number"
    $engine = Join-Path $dir 'game/Engine'
    $existing = $processes[$Number]
    if ($existing -and -not $existing.HasExited) { return }
    $trace = Join-Path $dir 'movement.log'
    Clear-Content -LiteralPath $trace -ErrorAction SilentlyContinue
    $start = [Diagnostics.ProcessStartInfo]::new((Join-Path $engine 'CoCMainWin32.exe'))
    $start.WorkingDirectory = $engine
    $start.UseShellExecute = $false
    $start.EnvironmentVariables['DCOTE_MP_SEAT'] = [string]$Number
    $start.EnvironmentVariables['DCOTE_MP_PROFILE'] = Join-Path $dir 'profile'
    $start.EnvironmentVariables['DCOTE_MP_TRACE'] = $trace
    $processes[$Number] = [Diagnostics.Process]::Start($start)
}

if ($Seat) {
    if ($Seat -eq 'Host') { Open-Seat 1 } else { Open-Seat 2 }
    return
}

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()
$form = New-Object Windows.Forms.Form
$form.Text = 'DCoTE Multiplayer Prototype'
$form.ClientSize = [Drawing.Size]::new(450,134)
$form.StartPosition = 'CenterScreen'
$map = New-Object Windows.Forms.Label
$map.Text = '01 House · Private test on this PC'
$map.SetBounds(16,18,410,24)
$hostButton = New-Object Windows.Forms.Button
$hostButton.Text = 'Host'
$hostButton.SetBounds(16,53,103,30)
$hostButton.Add_Click({ Open-Seat 1 })
$joinButton = New-Object Windows.Forms.Button
$joinButton.Text = 'Join'
$joinButton.SetBounds(127,53,103,30)
$joinButton.Add_Click({ Open-Seat 2 })
$status = New-Object Windows.Forms.Label
$status.SetBounds(16,99,410,23)
$status.Text = 'Start the host, then join from the second seat.'
$form.Controls.AddRange(@($map,$hostButton,$joinButton,$status))
$status.AutoEllipsis = $true
$timer = New-Object Windows.Forms.Timer
$timer.Interval = 300
$timer.Add_Tick({
    $hostRun = $processes[1] -and -not $processes[1].HasExited
    $joinRun = $processes[2] -and -not $processes[2].HasExited
    $hostButton.Enabled = -not $hostRun
    $joinButton.Enabled = $hostRun -and -not $joinRun
    if ($joinRun) {
        $receiving = @(foreach ($number in 1,2) {
            $trace = Join-Path $fixture "seat-$number/movement.log"
            if ((Test-Path -LiteralPath $trace) -and
                (Select-String -LiteralPath $trace -Pattern '| remote ' -SimpleMatch -Quiet)) { $number }
        })
        $status.Text = if ($receiving.Count -eq 2) { 'Both seats received movement data.' } else { 'Both seats started. Waiting for movement data.' }
    }
    elseif ($hostRun) { $status.Text = 'Host started. Open the second seat with Join.' }
    else { $status.Text = 'Start the host, then join from the second seat.' }
})
$joinButton.Enabled = $false
$timer.Start()
try { [void]$form.ShowDialog() }
finally { $timer.Dispose(); $form.Dispose() }
