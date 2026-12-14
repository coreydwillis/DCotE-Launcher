# This is an explicitly launched development UI, separate from the production launcher.
param(
    [ValidateSet('Host', 'Join')][string]$Seat,
    [string]$Address = '127.0.0.1',
    [string]$Code,
    [string]$Game,
    [switch]$ValidateOnly
)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot)
$fixture = Join-Path $root 'out/multiplayer-prototype'
$stockHash = 'F562E71E050565775F3BCF0DDBCEC07FDAC0DEDA4491EF98C956437AB61B13FE'
$processes = @{}

if ($Game) {
    $key = [Security.Cryptography.SHA256]::Create()
    try {
        $id = [BitConverter]::ToString($key.ComputeHash([Text.Encoding]::UTF8.GetBytes($Game))).Replace('-', '').Substring(0,16)
    } finally { $key.Dispose() }
    $fixture = Join-Path $env:LOCALAPPDATA "DCoTE Launcher/Multiplayer/01-House-v1-$id"
    if (-not (Test-Path -LiteralPath (Join-Path $fixture 'seat-2/profile'))) {
        if (Test-Path -LiteralPath $fixture) { $fixture += '-' + [Guid]::NewGuid().ToString('N') }
        & (Join-Path $PSScriptRoot 'prepare.ps1') -Game $Game -Output $fixture `
            -ModTool (Join-Path $Game '_HDPatch/DCoTE-mods/dcotemod.exe') -GameHook (Join-Path $Game 'Engine/scripts/CoCHD.asi') `
            -PrototypeHook (Join-Path $PSScriptRoot 'DCoTEMovement.asi') -Loader (Join-Path $Game 'Engine/dinput8.dll')
    }
}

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

function Open-Seat([int]$Number, [string]$Target, [string]$Session) {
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
    $start.EnvironmentVariables['DCOTE_MP_ADDRESS'] = $Target
    $start.EnvironmentVariables['DCOTE_MP_CODE'] = $Session
    $start.EnvironmentVariables['DCOTE_MP_PROFILE'] = Join-Path $dir 'profile'
    $start.EnvironmentVariables['DCOTE_MP_TRACE'] = $trace
    $processes[$Number] = [Diagnostics.Process]::Start($start)
}

if ($Seat) {
    if ($Seat -eq 'Host') { Open-Seat 1 $Address $Code } else { Open-Seat 2 $Address $Code }
    return
}

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()
$form = New-Object Windows.Forms.Form
$form.Text = 'DCoTE Multiplayer Prototype'
$form.ClientSize = [Drawing.Size]::new(455,198)
$form.StartPosition = 'CenterScreen'
$map = New-Object Windows.Forms.Label
$map.Text = '01 House · Two-player LAN preview'
$map.SetBounds(16,18,410,24)
$hostButton = New-Object Windows.Forms.Button
$hostButton.Text = 'Host'
$hostButton.SetBounds(16,120,103,30)
$joinButton = New-Object Windows.Forms.Button
$joinButton.Text = 'Join'
$joinButton.SetBounds(127,120,103,30)
$codeLabel = New-Object Windows.Forms.Label
$codeLabel.Text = 'Session code'
$codeLabel.SetBounds(16,55,165,24)
$codeBox = New-Object Windows.Forms.TextBox
$codeBox.Text = '{0:X8}' -f (Get-Random -Minimum 1 -Maximum ([int]::MaxValue))
$codeBox.SetBounds(190,52,235,24)
$ipLabel = New-Object Windows.Forms.Label
$ipLabel.Text = 'Host IPv4 address (Join only)'
$ipLabel.SetBounds(16,87,165,24)
$ipBox = New-Object Windows.Forms.TextBox
$ipBox.Text = $Address
$ipBox.SetBounds(190,84,235,24)
$status = New-Object Windows.Forms.Label
$status.SetBounds(16,161,410,24)
$status.Text = 'Use the same session code on both computers.'
$form.Controls.AddRange(@($map,$hostButton,$joinButton,$status,$codeLabel,$codeBox,$ipLabel,$ipBox))
$status.AutoEllipsis = $true
$hostButton.Add_Click({
    if ($codeBox.Text -notmatch '^(?!00000000)[0-9A-Fa-f]{8}$') { return }
    try { Open-Seat 1 '0.0.0.0' $codeBox.Text }
    catch { [void][Windows.Forms.MessageBox]::Show($_.Exception.Message, 'Multiplayer could not start') }
})
$joinButton.Add_Click({
    $target = $null
    if ($codeBox.Text -notmatch '^(?!00000000)[0-9A-Fa-f]{8}$' -or
        $ipBox.Text -notmatch '^\d{1,3}(\.\d{1,3}){3}$' -or
        -not [Net.IPAddress]::TryParse($ipBox.Text, [ref]$target) -or $target.Equals([Net.IPAddress]::Any)) { return }
    try { Open-Seat 2 $target.ToString() $codeBox.Text }
    catch { [void][Windows.Forms.MessageBox]::Show($_.Exception.Message, 'Multiplayer could not start') }
})
$timer = New-Object Windows.Forms.Timer
$timer.Interval = 300
$timer.Add_Tick({
    $hostRun = $processes[1] -and -not $processes[1].HasExited
    $joinRun = $processes[2] -and -not $processes[2].HasExited
    $validCode = $codeBox.Text -match '^(?!00000000)[0-9A-Fa-f]{8}$'
    $hostButton.Enabled = $validCode -and -not $hostRun
    $joinButton.Enabled = $validCode -and -not $joinRun
    if ($joinRun) {
        $trace = Join-Path $fixture 'seat-2/movement.log'
        $received = (Test-Path -LiteralPath $trace) -and
            (Select-String -LiteralPath $trace -Pattern '| remote ' -SimpleMatch -Quiet)
        $status.Text = if ($received) { 'Guest received movement data.' } else { 'Guest started. Waiting for the host.' }
    }
    elseif ($hostRun) { $status.Text = 'Host started. Share this PC address and the session code.' }
    else { $status.Text = 'Use the same session code on both computers.' }
})
$timer.Start()
try { [void]$form.ShowDialog() }
finally { $timer.Dispose(); $form.Dispose() }
