# Build first. Uses synthetic mod packs and reads the original settings from a GOG executable.
param([Parameter(Mandatory)][string]$Game)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root\out\obj\DCotELauncher.exe"))
$libraryType = $asm.GetType('DCoTEMods.Packs.ModLibrary', $true)
$preview = $asm.GetType('CoCHD.ModOverlap', $true).GetMethod('FindSettings')
$xml = $asm.GetType('DCoTEMods.Packs.SettingsXml', $true)
$loadLibrary = $libraryType.GetConstructor([type[]]@([string]))
$temporary = [IO.Path]::GetTempPath()
$fixture = Join-Path $temporary ('dcote-overlaps-' + [Guid]::NewGuid().ToString('N'))

function Write-Pack([string]$Id, [object[]]$Edits) {
    $folder = Join-Path $fixture "mods\ModPacks\$Id"
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    @{ id = $Id; name = $Id; settings = $Edits } | ConvertTo-Json -Depth 4 |
        Set-Content -LiteralPath (Join-Path $folder 'modpack.json') -Encoding ASCII
}

function Assert-Winner([string]$Winner) {
    $overlaps = $preview.Invoke($null, [object[]](, $library.EnabledPacks()))
    if ($overlaps.Count -ne 2) { throw "Expected two participating packs, got $($overlaps.Count)." }
    foreach ($entries in $overlaps.Values) {
        if ($entries.Count -ne 1 -or $entries[0].Winner.Id -ne $Winner) {
            throw "Expected one shared setting with $Winner taking precedence."
        }
    }
    $overlay = Join-Path $library.Overlay 'Settings\settings.xml'
    if (Test-Path -LiteralPath $overlay) { throw 'The preview wrote the overlay.' }
    $result = $library.Apply($null, $null)
    if ($result.Errors.Count) { throw ($result.Errors -join [Environment]::NewLine) }
    $applied = $xml.GetMethod('Get').Invoke($null, @([IO.File]::ReadAllText($overlay), 'StartupLoading/GameStartLevel'))
    if ($applied -ne $Winner) { throw "Apply wrote $applied, but the preview showed $Winner." }
    $library.Clear() | Out-Null
}

try {
    New-Item -ItemType Directory -Path (Join-Path $fixture 'Engine') -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $Game 'Engine\CoCMainWin32.exe') -Destination (Join-Path $fixture 'Engine')
    Write-Pack '01_HOUSE' @(
        @{ path = 'StartupLoading/GameStartLevel'; value = '01_HOUSE' }
        @{ path = 'StartupLoading/GameStartLevel[1]'; value = '01_HOUSE' }
    )
    Write-Pack '04_JAIL_BREAK' @(@{ path = '\startuploading[1]\gamestartlevel[1]\'; value = '04_JAIL_BREAK' })
    Write-Pack 'disabled' @(@{ path = 'StartupLoading/GameStartLevel'; value = 'disabled' })
    Write-Pack 'other-index' @(@{ path = 'StartupLoading/GameStartLevel[2]'; value = 'other-index' })

    $library = $loadLibrary.Invoke([object[]]@([string]$fixture))
    $library.SetEnabled('01_HOUSE', $true)
    $library.SetEnabled('04_JAIL_BREAK', $true)
    Assert-Winner '04_JAIL_BREAK'
    $library.Move('04_JAIL_BREAK', -1)
    Assert-Winner '01_HOUSE'
    $library.SetEnabled('04_JAIL_BREAK', $false)
    $library.SetEnabled('other-index', $true)
    $overlaps = $preview.Invoke($null, [object[]](, $library.EnabledPacks()))
    if ($overlaps.Count -ne 0) { throw 'A disabled pack, a duplicate edit, or a different setting index was counted.' }
    'PASS  settings preview agrees with Apply across aliases, duplicates, reordering, and disabling'

    $library.SetEnabled('01_HOUSE', $false)
    $library.SetEnabled('other-index', $false)
    $library.Save()
    $setup = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root\out\DCotELauncher_Setup.exe"))
    $id = 'dcote-launcher-fast-as-fuck'
    $manifestPath = "mods/ModPacks/$id/modpack.json"
    $stream = $setup.GetManifestResourceStream("payload/$manifestPath")
    if ($null -eq $stream) { throw 'Setup does not contain the built-in movement pack.' }
    $manifest = Join-Path $fixture $manifestPath
    New-Item -ItemType Directory -Path (Split-Path $manifest) -Force | Out-Null
    $destination = [IO.File]::Create($manifest)
    try { $stream.CopyTo($destination) }
    finally { $destination.Dispose(); $stream.Dispose() }
    $library.Reload()
    $pack = $library.Get($id)
    if ($null -eq $pack -or $pack.Name -cne 'Fast as Fuck' -or $library.IsEnabled($id)) {
        throw 'Expected the built-in pack to be visible and off on first install.'
    }
    $library.SetEnabled($id, $true)
    $library.Save()
    $library.Reload()
    if (-not $library.IsEnabled($id)) { throw 'The built-in pack did not stay enabled.' }
    $result = $library.Apply($null, $null)
    if ($result.Errors.Count) { throw ($result.Errors -join [Environment]::NewLine) }
    $original = $xml.GetMethod('ReadFromExe').Invoke($null, @([string](Join-Path $fixture 'Engine\CoCMainWin32.exe'), 'settings'))
    $overlay = Join-Path $library.Overlay 'Settings\settings.xml'
    $changed = [IO.File]::ReadAllText($overlay)
    $get = $xml.GetMethod('Get')
    $speedPaths = 'MoveSpeedCrawl', 'MoveSpeedWalk', 'MoveSpeedRun', 'MoveSpeedJump', 'MoveSpeedClimb',
                  'StrafeSpeedLean', 'MoveSpeedJumpDeepOne[2]'
    foreach ($path in $speedPaths) {
        $before = [double]$get.Invoke($null, @($original, "Player/$path"))
        $after = [double]$get.Invoke($null, @($changed, "Player/$path"))
        if ($before -le 0 -or $after -ne $before * 2.5) { throw "$path expected 2.5 times $before but got $after." }
    }
    foreach ($path in 'MoveSpeedModifierInAir', 'MoveSpeedJumpDeepOne[1]', 'MoveSpeedModifierDeepOne', 'MoveSpeedModifierDeepOne[2]') {
        if ($get.Invoke($null, @($changed, "Player/$path")) -ne $get.Invoke($null, @($original, "Player/$path"))) {
            throw "The pack changed the movement multiplier $path."
        }
    }
    $library.SetEnabled($id, $false)
    $library.Apply($null, $null) | Out-Null
    if (Test-Path -LiteralPath $overlay) { throw 'Disabling the built-in pack left a settings overlay active.' }
    'PASS  setup includes the movement pack, all seven speeds are 2.5 times stock, and disabling restores stock settings'
} finally {
    if (Test-Path -LiteralPath $fixture) {
        $absolute = (Resolve-Path -LiteralPath $fixture).Path
        $tempRoot = (Resolve-Path -LiteralPath $temporary).Path.TrimEnd('\', '/')
        if ([IO.Path]::GetDirectoryName($absolute) -eq $tempRoot -and
            [IO.Path]::GetFileName($absolute) -match '^dcote-overlaps-[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $absolute -Recurse -Force
        }
    }
}
