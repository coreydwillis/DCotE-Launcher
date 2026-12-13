# Keeps the launcher's languages in sync (src\common\Text.cs). It fails when:
#   - a text is missing or empty in a language, or still in English
#   - a translation has other placeholders ({0}, {1}) than the English text
#   - the code uses a text that doesn't exist
#   - an English text changed since -Base and a translation of it did not
#   powershell -ExecutionPolicy Bypass -File tests\languages_test.ps1 [-Base origin/main]
# If an English change needs no new translation, such as a typo, name the text in a commit message:
#   Translations-OK: btn_play, btn_apply
# build.ps1 runs this with -Base '' (no comparison). GitHub runs it on every pull request.
param([string]$Base = 'origin/main')
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false      # git show prints UTF-8
$root = Split-Path $PSScriptRoot
$file = 'src/common/Text.cs'
$script:fails = 0
function Fail([string]$what) { $script:fails++; "FAIL  $what" }

$literal = '"((?:[^"\\]|\\.)*)"'
function Read-Texts([string]$code) {
    $list = [regex]::Match($code, 'Languages = \{(.*?)\};').Groups[1].Value
    $codes = @([regex]::Matches($list, '\{ "(\w+)"') | ForEach-Object { $_.Groups[1].Value })
    $texts = New-Object 'System.Collections.Generic.Dictionary[string,string[]]'
    $twice = @()
    foreach ($m in [regex]::Matches($code, '\{ "(\w+)", new\[\] \{\s*((?:"(?:[^"\\]|\\.)*"[\s,]*)+)\} \}')) {
        $key = $m.Groups[1].Value
        if ($texts.ContainsKey($key)) { $twice += $key }
        $texts[$key] = [string[]]@([regex]::Matches($m.Groups[2].Value, $literal) | ForEach-Object { $_.Groups[1].Value })
    }
    @{ Codes = $codes; Texts = $texts; Twice = $twice; Entries = [regex]::Matches($code, '\{ "\w+", new\[\]').Count }
}
function Placeholders([string]$text) { (@([regex]::Matches($text, '\{\d+\}') | ForEach-Object { $_.Value }) | Sort-Object -Unique) -join ' ' }

$now = Read-Texts ([IO.File]::ReadAllText((Join-Path $root $file)))
$en = [array]::IndexOf($now.Codes, 'en')
if ($en -lt 0 -or $now.Texts.Count -lt 100) { throw "The texts in $file could not be read." }
if ($now.Entries -ne $now.Texts.Count + $now.Twice.Count) { Fail "$($now.Entries - $now.Texts.Count) entries could not be read. Write them like the others." }
foreach ($key in $now.Twice) { Fail "$key is there twice" }

# names, a version line, and a shortcut that Windows can't always save with a Japanese name
$sameAsEnglish = 'kiss_caption', 'tex_title', 'hero_launcher', 'su_hero', 'lnk_uninstall'
foreach ($key in $now.Texts.Keys) {
    $t = $now.Texts[$key]
    if ($t.Count -ne $now.Codes.Count) { Fail "$key has $($t.Count) texts, but there are $($now.Codes.Count) languages: $($now.Codes -join ', ')"; continue }
    for ($i = 0; $i -lt $t.Count; $i++) {
        if (-not $t[$i].Trim()) { Fail "$key is empty in $($now.Codes[$i])" }
        if ((Placeholders $t[$i]) -ne (Placeholders $t[$en])) { Fail "$key has other placeholders in $($now.Codes[$i]) than in English" }
        if ($i -ne $en -and $t[$i] -ceq $t[$en] -and ($t[$en] -split ' ').Count -ge 4 -and $sameAsEnglish -notcontains $key) { Fail "$key is still in English in $($now.Codes[$i])" }
    }
}

foreach ($source in Get-ChildItem (Join-Path $root 'src') -Recurse -Filter *.cs) {
    foreach ($m in [regex]::Matches([IO.File]::ReadAllText($source.FullName), 'T\.(?:Get|All)\("(\w+)"(?! \+)')) {
        if (-not $now.Texts.ContainsKey($m.Groups[1].Value)) { Fail "$($source.Name) uses $($m.Groups[1].Value), which isn't in $file" }
    }
}

if ($Base) {
    $from = & git -C $root merge-base $Base HEAD
    if ($LASTEXITCODE -ne 0) { throw "$Base was not found. Fetch it, or pass -Base '' to skip the comparison." }
    $before = Read-Texts ((& git -C $root show "${from}:$file") -join "`n")
    $reviewed = @(& git -C $root log --format=%B "$from..HEAD" | Where-Object { $_ -match '^Translations-OK:(.*)$' } | ForEach-Object { $Matches[1] -split '[,\s]+' })
    $was = [array]::IndexOf($before.Codes, 'en')
    if ($was -lt 0) { "note  $Base has no language list yet, nothing to compare" }
    else {
        foreach ($key in $now.Texts.Keys) {
            if (-not $before.Texts.ContainsKey($key) -or $reviewed -contains $key) { continue }
            $old = $before.Texts[$key]; $new = $now.Texts[$key]
            if ($old[$was] -ceq $new[$en]) { continue }
            $stale = @(for ($i = 0; $i -lt $new.Count; $i++) {
                $o = [array]::IndexOf($before.Codes, $now.Codes[$i])
                if ($i -ne $en -and $o -ge 0 -and $old[$o] -ceq $new[$i]) { $now.Codes[$i] }
            })
            if ($stale) { Fail "$key changed in English but not in: $($stale -join ', ')" }
        }
    }
}
if ($script:fails) { "== $($script:fails) FAILED"; exit 1 }
"== ALL PASSED ($($now.Texts.Count) texts in $($now.Codes -join ', '))"
exit 0
