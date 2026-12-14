# Files from other people (mod packs, zips) can't crash the launcher, fill the drive or choose what it starts.
# Build first. Works in a temporary folder.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$script:fails = 0
function Check($ok, $what) { if ($ok) { "PASS  $what" } else { $script:fails++; "FAIL  $what" } }
function Fails([scriptblock]$what) { try { & $what | Out-Null; $false } catch { $script:why = $_.Exception.GetBaseException().Message; $true } }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root\out\obj\DCotELauncher.exe"))
$any = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$json = $asm.GetType('DCoTEMods.Packs.MiniJson').GetMethod('Parse', $any)
$dir = Join-Path ([IO.Path]::GetTempPath()) ('cochd-files-' + [guid]::NewGuid().ToString('N'))
try {
    New-Item -ItemType Directory "$dir\mods\ModPacks\deep" | Out-Null
    Check ($json.Invoke($null, [object[]]([string](('[' * 60) + (']' * 60)))) -ne $null) 'JSON with 60 levels is read'
    $deep = ('[' * 100000) + (']' * 100000)
    Check (Fails { $json.Invoke($null, [object[]]([string]$deep)) }) "JSON with 100,000 levels is refused ($script:why)"
    [IO.File]::WriteAllText("$dir\mods\ModPacks\deep\modpack.json", '{"name":' + $deep + '}')
    $lib = [Activator]::CreateInstance($asm.GetType('DCoTEMods.Packs.ModLibrary'), [object[]]([string]$dir))
    Check ($lib.Packs.Count -eq 0 -and $lib.Broken.Count -eq 1) 'a mod pack with such a file is listed as broken'

    # a zip whose index claims a file of almost 4 GB, 2,000 times
    $zip = "$dir\big.zip"
    $z = [IO.Compression.ZipFile]::Open($zip, 'Create')
    foreach ($i in 1..2000) { $z.CreateEntry("f$i").Open().Dispose() }
    $z.Dispose()
    $b = [IO.File]::ReadAllBytes($zip)
    for ($i = 0; $i -lt $b.Length - 46; $i++) {
        if ($b[$i] -eq 0x50 -and $b[$i + 1] -eq 0x4B -and $b[$i + 2] -eq 1 -and $b[$i + 3] -eq 2) { [BitConverter]::GetBytes([uint32]'0xFFFFFFF0').CopyTo($b, $i + 24) }
    }
    [IO.File]::WriteAllBytes($zip, $b)
    $space = $asm.GetType('CoCHD.Archive').GetMethod('CheckZipSpace', $any)
    Check (Fails { $space.Invoke($null, [object[]]([string]$zip, [string]$dir)) }) "a zip larger than the drive is refused ($script:why)"

    $import = $lib.GetType().GetMethod('ImportZip')
    $z = [IO.Compression.ZipFile]::Open("$dir\pack.zip", 'Create')
    $w = New-Object IO.StreamWriter $z.CreateEntry('modpack.json').Open()
    $w.Write('{"format": 2, "id": "huge", "name": "Huge"}'); $w.Dispose()
    foreach ($i in 1..3) { $z.CreateEntry("files/$i.bin").Open().Dispose() }
    $z.Dispose()
    $b = [IO.File]::ReadAllBytes("$dir\pack.zip")
    $seen = 0
    for ($i = 0; $i -lt $b.Length - 46; $i++) {
        if ($b[$i] -eq 0x50 -and $b[$i + 1] -eq 0x4B -and $b[$i + 2] -eq 1 -and $b[$i + 3] -eq 2 -and $seen++) { [BitConverter]::GetBytes([uint32]'0xFFFFFFF0').CopyTo($b, $i + 24) }
    }
    [IO.File]::WriteAllBytes("$dir\pack.zip", $b)
    Check ((Fails { $import.Invoke($lib, [object[]]([string]"$dir\pack.zip")) }) -and $why -match '8 GB') "a mod pack that unpacks to 12 GB is refused ($script:why)"
    Check (-not (Get-ChildItem "$dir\mods\ModPacks" -Force -Filter '.import-*')) 'and leaves nothing behind'

    $windows = $asm.GetType('CoCHD.WindowsFiles')
    Check (Test-Path $windows.GetProperty('Explorer', $any).GetValue($null)) 'explorer.exe is started by its full path'
    $bare = Get-ChildItem "$root\src" -Recurse -Filter *.cs | Select-String 'Process(StartInfo|\.Start)\("[a-z]+\.exe"'
    Check (-not $bare) 'no Windows program is started by name alone'
    $bare | ForEach-Object { "      $_" }
    Check ($asm.GetCustomAttributes([Runtime.InteropServices.DefaultDllImportSearchPathsAttribute], $false).Count -eq 1) "Windows DLLs are loaded from Windows' folder only"
}
finally { Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue }
if ($script:fails) { "$($script:fails) FAILED"; exit 1 } else { 'all passed' }
