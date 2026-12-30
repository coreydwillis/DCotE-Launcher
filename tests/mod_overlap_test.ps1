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

function Copy-BundledPack($Setup, [string]$Id) {
    $manifestPath = "mods/ModPacks/$Id/modpack.json"
    $stream = $Setup.GetManifestResourceStream("payload/$manifestPath")
    if ($null -eq $stream) { throw "Setup does not contain $Id." }
    try {
        $manifest = Join-Path $fixture $manifestPath
        New-Item -ItemType Directory -Path (Split-Path $manifest) -Force | Out-Null
        $destination = [IO.File]::Create($manifest)
        try { $stream.CopyTo($destination) }
        finally { $destination.Dispose() }
    } finally { $stream.Dispose() }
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
    $enemyId = 'dcote-launcher-snail-mail'
    Copy-BundledPack $setup $id
    Copy-BundledPack $setup $enemyId
    $library.Reload()
    $pack = $library.Get($id)
    if ($null -eq $pack -or $pack.Name -cne 'Fast as Fuck' -or $library.IsEnabled($id)) {
        throw 'Expected the built-in pack to be visible and off on first install.'
    }
    $enemyPack = $library.Get($enemyId)
    if ($null -eq $enemyPack -or $enemyPack.Name -cne 'Snail Mail' -or $library.IsEnabled($enemyId)) {
        throw 'Expected Snail Mail to be visible and off on first install.'
    }
    $library.SetEnabled($id, $true)
    $library.SetEnabled($enemyId, $true)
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
        $times = if ($path -like 'MoveSpeedJump*') { 2 } else { 5 }   # a higher jump leaves the level
        if ($before -le 0 -or $after -ne $before * $times) { throw "$path expected $times times $before but got $after." }
    }
    foreach ($path in 'MoveSpeedModifierInAir', 'MoveSpeedJumpDeepOne[1]', 'MoveSpeedModifierDeepOne', 'MoveSpeedModifierDeepOne[2]') {
        if ($get.Invoke($null, @($changed, "Player/$path")) -ne $get.Invoke($null, @($original, "Player/$path"))) {
            throw "The pack changed the movement multiplier $path."
        }
    }
    $library.SetEnabled($id, $false)
    $result = $library.Apply($null, $null)
    if ($result.Errors.Count) { throw ($result.Errors -join [Environment]::NewLine) }
    if (Test-Path -LiteralPath $overlay) { throw 'Disabling the built-in pack left a settings overlay active.' }
    'PASS  setup includes the movement pack, five speeds are five times stock and the jumps two times, and disabling restores stock settings'

    $originalAi = $xml.GetMethod('ReadFromExe').Invoke($null, @([string](Join-Path $fixture 'Engine\CoCMainWin32.exe'), 'AISpeedSettings'))
    $aiOverlay = Join-Path $library.Overlay 'Settings\AISpeedSettings.xml'
    $changedAi = [IO.File]::ReadAllText($aiOverlay)
    $afterAi = @{}
    foreach ($leaf in $xml.GetMethod('Leaves').Invoke($null, @($changedAi))) {
        $afterAi[$leaf.Path] = $leaf.Value
    }
    $enemyProfiles = 4,5,6,7,10,13,24,25,26,29,35,37,42,43,44,45,48,49,51,52
    $halved = 0
    foreach ($leaf in $xml.GetMethod('Leaves').Invoke($null, @($originalAi))) {
        $expected = [decimal]$leaf.Value
        if ($leaf.Path -match '^ID(\d+)\[' -and [int]$Matches[1] -in $enemyProfiles) {
            $expected /= 2
            $halved++
        }
        if (-not $afterAi.ContainsKey($leaf.Path) -or [decimal]$afterAi[$leaf.Path] -ne $expected) {
            throw "Unexpected value at $($leaf.Path) in Snail Mail."
        }
    }
    if ($halved -ne 160) { throw "Expected 160 enemy movement settings. Found $halved." }
    $library.SetEnabled($enemyId, $false)
    $library.Apply($null, $null) | Out-Null
    if (Test-Path -LiteralPath $aiOverlay) { throw 'Disabling Snail Mail left an AI speed overlay active.' }
    'PASS  Snail Mail halves 160 speeds across 20 profiles, preserves every other AI speed, and can be disabled separately'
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
