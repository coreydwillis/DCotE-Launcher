# The launcher's own updates on Windows: what GitHub lists (UpdateCheck.Parse), the check of the downloaded setup, and
# the setup run that the launcher starts (/waitpid, /keepshortcuts). Build first. Uses a stand-in game, as
# platforms\tools\make_demo_game.py makes it, in a new folder in %TEMP%.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$script:fails = 0
function Check($ok, $what) { if ($ok) { "PASS  $what" } else { $script:fails++; "FAIL  $what" } }

$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root\out\obj\DCotELauncher.exe"))
$any = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$update = $asm.GetType('CoCHD.UpdateCheck')
function Call([string]$name, [object[]]$with) {
    try { , $update.GetMethod($name, $any).Invoke($null, $with) }
    catch { $e = $_.Exception; while ($e.InnerException) { $e = $e.InnerException }; throw $e }
}
function Field($o, [string]$name) { if ($o -eq $null) { $null } else { $o.GetType().GetField($name, $any).GetValue($o) } }

# ---- what GitHub lists ----
$hash = 'ab' * 32
function Answer([string]$tag = 'v0.7.0', [bool]$pre = $false, [string]$url, [string]$digest = "sha256:$hash", [string]$name) {
    if (-not $name) { $name = "DCoTE_Launcher_$($tag.TrimStart('v'))_Windows_Setup.exe" }
    if (-not $url) { $url = "https://github.com/coreydwillis/DCotE-Launcher/releases/download/$tag/$name" }
    $asset = @{ name = $name; size = 1234; browser_download_url = $url }
    if ($digest) { $asset.digest = $digest }
    [string](@{ tag_name = $tag; prerelease = $pre; draft = $false; html_url = "https://github.com/coreydwillis/DCotE-Launcher/releases/tag/$tag"
       assets = @(@{ name = 'DCoTE_Launcher_0.7.0_macOS.dmg'; size = 5 }, $asset) } | ConvertTo-Json -Depth 5)
}
$r = Call 'Parse' @(, (Answer))
$setup = Field $r 'Setup'
Check ((Field $r 'Version') -eq '0.7.0' -and (Field $setup 'Sha256') -eq $hash -and (Field $setup 'Size') -eq 1234) 'a release with its setup and SHA-256'
Check ((Field (Call 'Parse' @(, (Answer -digest ''))) 'Setup') -eq $null) 'without a SHA-256, only the release page'
Check ((Field (Call 'Parse' @(, (Answer -digest 'sha256:xyz'))) 'Setup') -eq $null) 'nor with a wrong one'
Check ((Field (Call 'Parse' @(, (Answer -url 'https://example.com/DCoTE_Launcher_0.7.0_Windows_Setup.exe'))) 'Setup') -eq $null) 'nor from another site'
Check ((Field (Call 'Parse' @(, (Answer -tag 'v0.6.9-windows.18'))) 'Version') -eq '0') "a test build of one system isn't offered"
Check ((Field (Call 'Parse' @(, (Answer -pre $true))) 'Version') -eq '0') "nor a pre-release"
Check ((Field (Call 'Parse' @(, (Answer -name 'DCoTE_Launcher_0.7.0_Linux.tar.xz'))) 'Setup') -eq $null) 'a release without the setup: its page'
Check ((Call 'SetupArgs' @('C:\Games\DCotE\', 42)) -eq '/install /open /keepshortcuts /dir="C:\Games\DCotE" /waitpid=42') "the setup's arguments"

# ---- the downloaded file ----
$work = Join-Path ([IO.Path]::GetTempPath()) ('dcote-self-update-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null
try {
    $file = Join-Path $work 'abc'
    [IO.File]::WriteAllText($file, 'abc')
    $good = [Activator]::CreateInstance($asm.GetType('CoCHD.UpdateCheck+Asset'))
    $good.GetType().GetField('Sha256').SetValue($good, 'ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad')
    $good.GetType().GetField('Size').SetValue($good, [long]3)
    $failed = try { $null = Call 'Verify' @([string]$file, $good.psobject.BaseObject); $false } catch { $true }
    Check (-not $failed -and (Test-Path $file)) 'the right file passes'
    $good.GetType().GetField('Sha256').SetValue($good, $hash)
    $failed = try { $null = Call 'Verify' @([string]$file, $good.psobject.BaseObject); $false } catch { $true }
    Check ($failed -and -not (Test-Path $file)) 'another one is refused and deleted'

    # ---- the setup that the launcher starts ----
    $setupExe = "$root\out\DCotELauncher_Setup.exe"
    $game = Join-Path $work 'game'
    python "$root\platforms\tools\make_demo_game.py" $game | Out-Null
    Copy-Item "$game\Engine\CoCMainWin32.exe" "$game\Engine\CoCDCoTELauncher.exe"     # GOG's launcher, which the setup backs up
    function Run-Setup([string[]]$with) { (Start-Process $setupExe -ArgumentList ($with + "/dir=`"$game`"", '/silent') -Wait -PassThru).ExitCode }
    $code = Run-Setup '/install', '/nodesktop', '/nostartmenu'
    if ($code) { Get-Content "$([IO.Path]::GetTempPath())DCotELauncher_Setup.log" | Select-Object -Last 8 }
    Check ($code -eq 0 -and (Test-Path "$game\Engine\DCotELauncher.exe")) 'installed over the stand-in game'
    $desktop = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Dark Corners of the Earth Launcher.lnk'
    $hadDesktop = Test-Path $desktop

    # the launcher: a process that ends after about three seconds
    $launcher = Start-Process "$env:windir\System32\ping.exe" -ArgumentList '-n', '4', '127.0.0.1' -WindowStyle Hidden -PassThru
    $code = Run-Setup '/install', '/keepshortcuts', "/waitpid=$($launcher.Id)"
    Check ($code -eq 0 -and $launcher.HasExited) 'the update waits for the launcher to close'
    Check ((Test-Path $desktop) -eq $hadDesktop) 'and keeps the shortcuts as they were'
    $watch = [Diagnostics.Stopwatch]::StartNew()
    Check ((Run-Setup '/install', '/keepshortcuts', '/waitpid=999999') -eq 0 -and $watch.Elapsed.TotalSeconds -lt 30) "a launcher that has closed isn't waited for"
    Check ((Run-Setup '/uninstall') -eq 0) 'uninstalled'
}
finally {
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
}
if ($script:fails) { "$($script:fails) FAILED"; exit 1 } else { 'all passed' }
