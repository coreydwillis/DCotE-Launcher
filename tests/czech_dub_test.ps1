# Offline test: importing the Czech dub from a ZIP or folder. Every file used here is made up. Build first.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$script:fails = 0
function Check($ok, $what) { if ($ok) { "PASS  $what" } else { $script:fails++; "FAIL  $what" } }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root\out\obj\DCotELauncher.exe"))
$dub = $asm.GetType('CoCHD.CzechDub')
$any = [Reflection.BindingFlags]'Static,Public,NonPublic'
function New-Job { [Activator]::CreateInstance($asm.GetType('CoCHD.Job'), $true) }
function Import([string]$game, [string]$source, $job = (New-Job)) { $dub.GetMethod('Import', $any).Invoke($null, @($game, $source, $job)) }
function Available([string]$game) { $dub.GetMethod('Available', $any).Invoke($null, @($game)) }
function Fails([scriptblock]$what) { try { & $what | Out-Null; $false } catch { $true } }
function New-Zip([string]$path, [hashtable]$files) {
    $zip = [IO.Compression.ZipFile]::Open($path, 'Create')
    try {
        foreach ($f in $files.GetEnumerator()) {
            $w = New-Object IO.StreamWriter ($zip.CreateEntry($f.Key).Open())
            $w.Write($f.Value); $w.Dispose()
        }
    } finally { $zip.Dispose() }
}

$tmp = [IO.Path]::Combine([IO.Path]::GetTempPath(), 'cochd-dub-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory "$tmp\game" | Out-Null
try {
    $game = "$tmp\game"; $voices = "$game\mods\.VoicePacks\Czech\Pc Sound\Voice"
    $good = @{ 'Pc Sound/Voice/GLOBAL/000001.ogg' = 'OggS one'; 'Pc Sound/Voice/01_HOUSE/000002.ogg' = 'OggS two' }

    New-Zip "$tmp\music.zip" @{ 'Pc Sound/Music/a.ogg' = 'OggS' }
    Check (-not (Import $game "$tmp\music.zip") -and -not (Available $game)) 'a ZIP without the voices is refused'

    New-Zip "$tmp\good.zip" ($good + @{ 'Pc Sound/Voice/GLOBAL/run.exe' = 'MZ'; 'readme.txt' = 'x'; 'Pc Sound/Voice/../../../evil.ogg' = 'OggS' })
    Check ((Import $game "$tmp\good.zip") -and (Available $game)) 'the dub ZIP is added'
    Check ([IO.File]::ReadAllText("$voices\GLOBAL\000001.ogg") -eq 'OggS one') 'voice files arrive unchanged'
    Check (@(Get-ChildItem $tmp -Recurse -Include run.exe, evil.ogg, readme.txt).Count -eq 0) 'other files and paths outside the folder are ignored'

    New-Zip "$tmp\fake.zip" ($good + @{ 'Pc Sound/Voice/GLOBAL/000003.ogg' = 'not a sound' })
    Check ((Fails { Import $game "$tmp\fake.zip" }) -and (Available $game) -and (Test-Path "$voices\GLOBAL\000001.ogg")) 'a broken ZIP fails and keeps the dub that was there'

    $cancelled = New-Job; $cancelled.Cancel()
    Check ((Fails { Import $game "$tmp\good.zip" $cancelled }) -and (Test-Path "$voices\GLOBAL\000001.ogg")) 'a cancelled import keeps the dub that was there'

    New-Item -ItemType Directory "$tmp\folder\Voice\GLOBAL", "$tmp\folder\Voice\01_HOUSE" | Out-Null
    [IO.File]::WriteAllText("$tmp\folder\Voice\GLOBAL\000009.ogg", 'OggS new')
    [IO.File]::WriteAllText("$tmp\folder\Voice\01_HOUSE\000002.ogg", 'OggS two')
    Check ((Import $game "$tmp\folder") -and (Test-Path "$voices\GLOBAL\000009.ogg") -and -not (Test-Path "$voices\GLOBAL\000001.ogg")) 'a folder replaces the earlier import'
    Check (@(Get-ChildItem "$game\mods\.VoicePacks" -Directory -Force).Count -eq 1) 'no temporary folders stay behind'
} finally { Remove-Item -LiteralPath $tmp -Recurse -Force }
if ($script:fails) { "$($script:fails) FAILED"; exit 1 }
'all passed'
