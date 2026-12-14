# Build first. Uses synthetic mod packs and reads the original settings from a GOG executable.
param([Parameter(Mandatory)][string]$Game)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root\out\obj\DCotELauncher.exe"))
$libraryType = $asm.GetType('DCoTEMods.Packs.ModLibrary', $true)
$preview = $asm.GetType('CoCHD.ModOverlap', $true).GetMethod('FindSettings')
$xml = $asm.GetType('DCoTEMods.Packs.SettingsXml', $true)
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

    $library = $libraryType.GetConstructor([type[]]@([string])).Invoke([object[]]@([string]$fixture))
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
