# Stage two private copies. This script does not start the game.
param(
    [Parameter(Mandatory)][string]$Game,
    [Parameter(Mandatory)][string]$ModTool,
    [Parameter(Mandatory)][string]$GameHook,
    [string]$Output,
    [string]$PrototypeHook,
    [string]$Loader
)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot)
$source = (Resolve-Path -LiteralPath $Game).Path
$tool = (Resolve-Path -LiteralPath $ModTool).Path
$hook = (Resolve-Path -LiteralPath $GameHook).Path
if (-not $Output) { $Output = Join-Path $root 'out/multiplayer-prototype' }
if (Test-Path -LiteralPath $output) { throw "Choose a clean checkout or move the previous fixture at $output." }

$stockHash = 'F562E71E050565775F3BCF0DDBCEC07FDAC0DEDA4491EF98C956437AB61B13FE'
$exe = @('Engine/CoCMainWin32.exe', '_HDPatch_Backup/Engine/CoCMainWin32.exe') |
    ForEach-Object { Join-Path $source $_ } |
    Where-Object { (Test-Path -LiteralPath $_) -and (Get-FileHash -LiteralPath $_).Hash -eq $stockHash } |
    Select-Object -First 1
if (-not $exe) { throw 'The movement prototype needs the original GOG 1.0(A) executable.' }

function Invoke-ModTool {
    & $tool @args
    if ($LASTEXITCODE -ne 0) { throw "dcotemod failed with exit code $LASTEXITCODE." }
}

function Copy-Game([string]$From, [string]$To, [string[]]$Extra) {
    & robocopy $From $To /E /MT:12 /R:0 /W:0 /NFL /NDL /NJH /NJS /NP @Extra
    if ($LASTEXITCODE -ge 8) { throw "Copy failed with exit code $LASTEXITCODE." }
}

$build = Join-Path $output 'build'
New-Item -ItemType Directory $build | Out-Null
if ($PrototypeHook) {
    Copy-Item -LiteralPath $PrototypeHook -Destination "$build/DCoTEMovement.asi"
} else {
    $vcvars = 'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars32.bat'
    if ($Output -ne (Join-Path $root 'out/multiplayer-prototype') -or -not (Test-Path -LiteralPath $vcvars)) {
        throw 'Use the default output with the Visual Studio 2022 x86 Build Tools, or supply a prebuilt PrototypeHook.'
    }
    Push-Location $root
    try {
        cmd /c ('call "' + $vcvars + '" >nul && cl /nologo /W3 /WX /O1 /MT /LD /D_CRT_SECURE_NO_WARNINGS tools\multiplayer\movement.c /Fo:out\multiplayer-prototype\build\ /link /OUT:out\multiplayer-prototype\build\DCoTEMovement.asi ws2_32.lib shell32.lib && cl /nologo /W3 /WX /O1 /MT /D_CRT_SECURE_NO_WARNINGS tools\multiplayer\movement_test.c /Fo:out\multiplayer-prototype\build\ /Fe:out\multiplayer-prototype\build\movement_test.exe ws2_32.lib shell32.lib')
        if ($LASTEXITCODE -ne 0) { throw 'The x86 prototype build failed.' }
    } finally { Pop-Location }
}

$first = Join-Path $output 'seat-1/game'
# Exclude original game add-ons, old patch data, and every stock intro/logo variant.
$ignore = @('/XD', 'mods', '_HDPatch', '_HDPatch_Backup', 'Installers', 'crashes', 'reshade-shaders',
    (Join-Path $source 'Engine\scripts'),
    '/XF', '*.lnk', 'd3d9.dll', 'd3d9.dll.off', 'ReShade*',
    'beth_logo.wmv', 'hf_logo.wmv', 'cocdcote_logo*.wmv', 'legal*.wmv', 'warning*.wmv')
Copy-Game $source $first $ignore
Copy-Item -LiteralPath $exe -Destination "$first/Engine/CoCMainWin32.exe" -Force
$asiFolder = Join-Path $first 'Engine/scripts'
New-Item -ItemType Directory -Path $asiFolder -Force | Out-Null
if (-not $Loader) { $Loader = Join-Path $root 'payload/Engine/dinput8.dll' }
Copy-Item -LiteralPath $Loader -Destination "$first/Engine/dinput8.dll" -Force
Copy-Item -LiteralPath $hook -Destination "$asiFolder/CoCHD.asi"
Copy-Item -LiteralPath "$build/DCoTEMovement.asi" -Destination $asiFolder
$template = Join-Path $PSScriptRoot 'CoCHD-preview.ini'
if (-not (Test-Path -LiteralPath $template)) { $template = Join-Path $root 'payload/Engine/scripts/CoCHD.ini' }
$ini = [IO.File]::ReadAllText($template)
$ini = $ini -replace '(?m)^Mode=fullscreen','Mode=windowed' -replace '(?m)^Resolution=auto','Resolution=960x720' `
    -replace '(?m)^Log=0','Log=1' -replace '(?m)^LoadingScreenTime=10','LoadingScreenTime=0'
[IO.File]::WriteAllText("$asiFolder/CoCHD.ini", $ini)

$bundle = Join-Path $output 'bundle'
Invoke-ModTool unbatch "$first/Scripts/01_house.bat" "$bundle/bin" --lists "$bundle/lists"
$compiled = Join-Path $output 'scripts'
Invoke-ModTool compile (Join-Path $PSScriptRoot 'scripts') $compiled
Copy-Item -LiteralPath "$compiled/01_house/house1.bin" -Destination "$bundle/bin/scripts/01_house/house1.bin" -Force
New-Item -ItemType Directory -Path "$bundle/bin/scripts/01_house/multiplayer" -Force | Out-Null
Copy-Item -LiteralPath "$compiled/01_house/multiplayer/proxy.bin" -Destination "$bundle/bin/scripts/01_house/multiplayer/proxy.bin"
$list = Join-Path $bundle 'lists/01_house.lst'
Add-Content -LiteralPath $list -Value 'scripts\01_house\multiplayer\proxy.bin' -Encoding ascii
New-Item -ItemType Directory -Path "$first/mods/Scripts" -Force | Out-Null
Invoke-ModTool batch "$bundle/bin" $list "$first/mods/Scripts"
Invoke-ModTool xml set settings 'StartupLoading/GameStartLevel' '01_HOUSE' --game $first --work $bundle
Invoke-ModTool xml apply --game $first --work $bundle

Copy-Game $first (Join-Path $output 'seat-2/game') @()
foreach ($seat in 1,2) {
    New-Item -ItemType Directory -Path "$output/seat-$seat/profile" | Out-Null
}
"Prepared $output. Run tools\multiplayer\lobby.ps1 to use Host and Join."
