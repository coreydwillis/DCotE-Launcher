# Offline tests: adding and removing Sharp Corners and ReShade files. Every file used here is made up.
#   addons_test.ps1 [-Game <copy of the game> -Textures <archives or folders> -ReShade <archives or folders>]
# Build first. With -Game, real downloads are added to the copy as well; they stay there for a look at the launcher.
param([string]$Game, [string[]]$Textures, [string[]]$ReShade)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$script:fails = 0
function Check($ok, $what) { if ($ok) { "PASS  $what" } else { $script:fails++; "FAIL  $what" } }

$asm = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root\out\obj\DCotELauncher.exe"))
$any = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
function New-Of([string]$type, [object[]]$with = @()) { , [Activator]::CreateInstance($asm.GetType("CoCHD.$type"), $any, $null, $with, $null) }
function Call($o, [string]$name, [object[]]$with = @()) {
    try { , $o.GetType().GetMethod($name, $any).Invoke($o, $with) }
    catch { $e = $_.Exception; while ($e.InnerException) { $e = $e.InnerException }; throw $e }
}
function Get-Of($o, [string]$name) { , $o.GetType().GetProperty($name, $any).GetValue($o, $null) }
function Add-To($o, [string[]]$sources) { Call $o 'Add' @($sources, (New-Of 'Job')) }
function Fails([scriptblock]$what) { try { & $what | Out-Null; $null } catch { $_.Exception.Message } }
function Put([string]$path, [string]$text, [int]$day = 1) {
    New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
    [IO.File]::WriteAllText($path, $text)
    [IO.File]::SetLastWriteTime($path, (Get-Date '2020-01-01').AddDays($day))
}
function Snap([string]$dir) { @(Get-ChildItem $dir -Recurse -File | Sort-Object FullName | ForEach-Object { '{0}|{1}' -f $_.FullName.Substring($dir.Length), (Get-FileHash $_.FullName).Hash }) -join "`n" }
function Text([string]$path) { [IO.File]::ReadAllText($path) }

$csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
function New-Dll([string]$path, [string]$product, [string]$version, [string]$platform = 'x86') {
    New-Item -ItemType Directory -Force (Split-Path $path) | Out-Null
    $cs = Join-Path $tmp 'dll.cs'
    [IO.File]::WriteAllText($cs, "[assembly: System.Reflection.AssemblyProduct(`"$product`")] [assembly: System.Reflection.AssemblyFileVersion(`"$version`")] class X {}")
    & $csc /nologo /target:library "/platform:$platform" "/out:$path" $cs
    if ($LASTEXITCODE) { throw 'csc failed' }
}

$tmp = [IO.Path]::Combine([IO.Path]::GetTempPath(), 'cochd-addons-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $tmp | Out-Null
try {
    $dir = "$tmp\game"
    Put "$dir\Resources\Xbox\01_HOUSE.pc.xbd" 'small'
    Put "$dir\Resources\Xbox\01_HOUSE.xbd" 'level'
    Put "$dir\MainMenu\a.dds" 'a'
    Put "$dir\Engine\CoCMainWin32.exe" 'exe'
    Put "$dir\Engine\other.ini" "[x]`r`ny=1"
    New-Item -ItemType Directory "$dir\mods" | Out-Null
    $clean = Snap $dir

    '== texture pack'
    $tex = New-Of 'TexturePack' @($dir)
    $store = "$dir\mods\.TexturePacks\SharpCorners"
    Put "$tmp\main\Pack\Resources\Xbox\01_HOUSE.pc.xbd" 'large' 5
    Put "$tmp\main\Pack\Resources\Xbox\01_HOUSE.xbd" 'level' 5
    Put "$tmp\main\Pack\MainMenu\a.dds" 'bigger' 5
    Put "$tmp\main\Pack\MainMenu\new.dds" 'not in the game' 5
    Put "$tmp\main\Pack\MainMenu\evil.exe" 'no' 5
    Put "$tmp\main\Pack\Readme.txt" 'read' 5
    Put "$tmp\patch\Resources\Xbox\01_HOUSE.pc.xbd" 'patched' 9
    Compress-Archive "$tmp\main\Pack" "$tmp\main.zip"
    Compress-Archive "$tmp\patch\Resources" "$tmp\patch.zip"
    Add-To $tex @("$tmp\patch.zip") | Out-Null
    $n = Add-To $tex @("$tmp\main.zip")
    $have = @(Get-ChildItem $store -Recurse -File | ForEach-Object Name | Sort-Object)
    Check ("$have" -eq '01_HOUSE.pc.xbd a.dds') "only changed pictures and models of the game are kept ($have)"
    Check ((Text "$store\Resources\Xbox\01_HOUSE.pc.xbd") -eq 'patched' -and $n -eq 1) 'the patch stays, also when the main pack is added after it'
    Check ((Text "$dir\MainMenu\a.dds") -eq 'a') "the game's files aren't touched"
    Check (-not (Test-Path "$dir\mods\.TexturePacks\.new")) 'nothing temporary is left'
    Call $tex 'Remove' | Out-Null
    Check ((Snap $dir) -eq $clean -and (Test-Path "$dir\mods") -and -not (Test-Path "$dir\mods\.TexturePacks")) 'removed without a trace'
    Add-To $tex @("$tmp\main") | Out-Null
    Check ((Get-Of $tex 'Installed') -and (Test-Path "$tmp\main\Pack\MainMenu\a.dds")) 'an unpacked folder works and is kept'
    Call $tex 'Remove' | Out-Null
    $bytes = [IO.File]::ReadAllBytes("$tmp\main.zip")
    [IO.File]::WriteAllBytes("$tmp\cut.zip", [byte[]]$bytes[0..([int]($bytes.Length * 0.6))])
    [IO.File]::WriteAllBytes("$tmp\none.zip", [byte[]]@())
    Check ((Fails { Add-To $tex @("$tmp\cut.zip") }) -like '*cut.zip*') 'an incomplete download is refused'
    Check ((Fails { Add-To $tex @("$tmp\none.zip") }) -like '*none.zip*') 'an empty download is refused'
    $job = New-Of 'Job'; Call $job 'Cancel' | Out-Null
    Check ($null -ne (Fails { Call $tex 'Add' @([string[]]@("$tmp\main.zip"), $job) })) 'cancel stops the work'
    Check ((Snap $dir) -eq $clean -and -not (Test-Path "$dir\mods\.TexturePacks")) 'none of them leaves files behind'

    '== ReShade'
    $rs = New-Of 'ReShade' @($dir)
    New-Dll "$tmp\setup\ReShade32.dll" 'ReShade' '6.8.0.1'
    New-Dll "$tmp\setup\ReShade64.dll" 'ReShade' '6.8.0.1' 'x64'
    New-Dll "$tmp\look\Look\d3d9.dll" 'ReShade' '5.3.0.1'
    Put "$tmp\look\Look\reshade-shaders\Shaders\ReShade.fxh" 'base'
    Put "$tmp\look\Look\reshade-shaders\Shaders\SweetFX\CRT.fx" 'crt'
    Put "$tmp\look\Look\reshade-shaders\Shaders\qUINT\qUINT_bloom.fx" 'bloom'
    Put "$tmp\look\Look\reshade-shaders\Textures\SweetFX\t.png" 'png'
    Put "$tmp\look\Look\ReShade.ini" "[GENERAL]`r`nIntermediateCachePath=C:\Users\someone`r`nPreprocessorDefinitions=DEPTH=0"
    Put "$tmp\look\Look\Look.ini" "Techniques=Bloom@qUINT_bloom.fx,AdvancedCRT@CRT.fx`r`nTechniqueSorting=Bloom@qUINT_bloom.fx,AdvancedCRT@CRT.fx`r`n`r`n[CRT.fx]`r`nAmount=0.500000`r`nBrightness=1.180000"
    Put "$tmp\quint\q-master\Shaders\qUINT_bloom.fx" 'bloom2' 9
    Put "$tmp\quint\q-master\Shaders\qUINT_sharp.fx" 'sharp' 9
    Compress-Archive "$tmp\look\Look" "$tmp\look.zip"
    Compress-Archive "$tmp\quint\q-master" "$tmp\quint.zip"
    Compress-Archive "$tmp\setup\*" "$tmp\setup.zip"
    $e = "$dir\Engine"
    Add-To $rs @("$tmp\look.zip") | Out-Null
    Check ((Get-Of $rs 'On') -and (Get-Of $rs 'VersionText') -eq '5.3.0' -and (Get-Of $rs 'HasBase')) 'a bundle sets ReShade up and turns it on'
    Check (-not (Get-Of $rs 'HasQuint') -and -not (Get-Of $rs 'HasNostalgy')) 'a bundle with parts of qUINT doesn''t count as qUINT or Nostalgy'
    $ini = Text "$e\ReShade.ini"
    Check ($ini -notlike '*someone*' -and $ini -like '*PreprocessorDefinitions=DEPTH=0*' -and $ini -like '*PresetPath=.\Look.ini*' -and $ini -like '*.\reshade-shaders\Shaders,.\reshade-shaders\Shaders\qUINT,.\reshade-shaders\Shaders\SweetFX*') 'ReShade.ini is written without the author''s folders'
    Call $rs 'SetOn' @($false) | Out-Null
    Check (-not (Get-Of $rs 'On') -and (Get-Of $rs 'Installed') -and -not (Test-Path "$e\d3d9.dll")) 'off takes the DLL out of the game''s way'
    Add-To $rs @("$tmp\setup.zip", "$tmp\quint.zip") | Out-Null
    Check ((Get-Of $rs 'VersionText') -eq '6.8.0' -and -not (Get-Of $rs 'On')) 'a newer ReShade replaces the older one and stays off'
    Check (Get-Of $rs 'HasQuint') 'qUINT counts as added'
    Call $rs 'SetOn' @($true) | Out-Null
    Add-To $rs @("$tmp\look.zip") | Out-Null
    Check ((Get-Of $rs 'VersionText') -eq '6.8.0' -and (Get-Of $rs 'On')) 'an older one doesn''t replace it'
    $q = @(Get-ChildItem "$e\reshade-shaders" -Recurse -Filter 'qUINT_*' | ForEach-Object { $_.FullName.Substring($e.Length) } | Sort-Object)
    Check ("$q" -eq '\reshade-shaders\Shaders\qUINT\qUINT_bloom.fx \reshade-shaders\Shaders\qUINT\qUINT_sharp.fx' -and (Text "$e\reshade-shaders\Shaders\qUINT\qUINT_bloom.fx") -eq 'bloom2') 'each effect is there once, the newer file wins'

    $before = Call $rs 'Read' @('Look.ini')
    Check ($before['crt'].Key -and $before['crt'].Value -eq 50 -and -not $before['sharp'].Key -and $before['sharp'].Value -eq 70 -and $before['bloom'].Value -eq 120) 'the preset is read, with the effects'' defaults'
    $kv = [Collections.Generic.KeyValuePair[bool, int]]
    $after = Call $rs 'Read' @('Look.ini')
    $after['crt'] = $kv::new($false, 50); $after['sharp'] = $kv::new($true, 85)
    Call $rs 'Write' @('Look.ini', $before, $after) | Out-Null
    $p = Text "$e\Look.ini"
    Check ($p -like "Techniques=Bloom@qUINT_bloom.fx,DELC_Sharpen@qUINT_sharp.fx`r`n*" -and $p -like '*SHARP_STRENGTH=0.850000*' -and $p -like '*Brightness=1.180000*' -and $p -notlike '*BLOOM_INTENSITY*') 'only what changed is written'
    $again = Call $rs 'Read' @('Look.ini'); $on = Call $rs 'Read' @('Look.ini'); $on['crt'] = $kv::new($true, 50)
    Call $rs 'Write' @('Look.ini', $again, $on) | Out-Null
    Check ((Text "$e\Look.ini") -like 'Techniques=Bloom@qUINT_bloom.fx,AdvancedCRT@CRT.fx,DELC_Sharpen@qUINT_sharp.fx*') 'an effect returns to its place in the order'
    Call $rs 'SetOn' @($false) | Out-Null
    [IO.File]::WriteAllText("$e\ReShade.log", 'log')
    Call $rs 'Uninstall' | Out-Null
    Remove-Item "$dir\_HDPatch" -ErrorAction SilentlyContinue
    $left = Snap $dir
    Check ($left -eq $clean -and -not (Test-Path "$e\reshade-shaders")) 'removed without a trace'; if ($left -ne $clean) { $left }

    Add-To $rs @("$tmp\setup.zip", "$tmp\quint.zip") | Out-Null
    Check ((Get-Of $rs 'Preset') -eq 'DCotE-Preset.ini' -and -not (Get-Of $rs 'HasBase') -and (Call $rs 'Read' @('DCotE-Preset.ini'))['sharp'].Key) 'ReShade and qUINT alone get a preset with sharpening, and the missing base is noticed'
    Call $rs 'Uninstall' | Out-Null
    Check ((Fails { Add-To $rs @("$tmp\main.zip") }) -like '*main.zip*') 'an unrelated archive is refused'

    Copy-Item "$tmp\setup\ReShade32.dll" "$e\d3d9.dll"
    Call $rs 'SetOn' @($false) | Out-Null
    Call $rs 'Uninstall' | Out-Null
    Check (Get-Of $rs 'On') 'a ReShade installed by hand survives and is turned on again'
    New-Dll "$e\d3d9.dll" 'Other wrapper' '1.0.0.0'
    $hash = (Get-FileHash "$e\d3d9.dll").Hash
    $said = Fails { Add-To $rs @("$tmp\look.zip") }
    Call $rs 'Uninstall' | Out-Null
    Check ((Get-Of $rs 'Blocked') -and $said -like '*d3d9.dll*' -and (Get-FileHash "$e\d3d9.dll").Hash -eq $hash) 'another program''s d3d9.dll is left alone'
}
finally { Remove-Item $tmp -Recurse -Force }

if ($Game) {
    '== real downloads'
    if ($Textures) {
        $tex = New-Of 'TexturePack' @($Game)
        $t = [Diagnostics.Stopwatch]::StartNew()
        $n = Add-To $tex $Textures
        $files = @(Get-ChildItem "$Game\mods\.TexturePacks\SharpCorners" -Recurse -File)
        Check ($n -gt 0) ('{0} texture files, {1:N2} GB, {2:N0} s' -f $files.Count, (($files | Measure-Object Length -Sum).Sum / 1e9), $t.Elapsed.TotalSeconds)
    }
    foreach ($source in $ReShade) {
        $rs = New-Of 'ReShade' @($Game)
        Add-To $rs @($source) | Out-Null
        'added {0}: ReShade {1}, on {2}, base effects {3}, preset {4}, Nostalgy {5}, qUINT {6}' -f (Split-Path $source -Leaf), (Get-Of $rs 'VersionText'), (Get-Of $rs 'On'), (Get-Of $rs 'HasBase'), (Get-Of $rs 'Preset'), (Get-Of $rs 'HasNostalgy'), (Get-Of $rs 'HasQuint')
    }
}
if ($script:fails) { "$($script:fails) FAILED"; exit 1 } else { 'all passed' }
