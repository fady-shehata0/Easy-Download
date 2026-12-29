$ErrorActionPreference = "Stop"
$localizationPath = "EasyDownload\Services\Localization.cs"
$localization = Get-Content -LiteralPath $localizationPath -Raw
$defined = [regex]::Matches($localization, '"(?<key>[A-Za-z][A-Za-z0-9]*)"\s*=>') |
    ForEach-Object { $_.Groups["key"].Value } | Sort-Object -Unique

$localizationFullPath = (Resolve-Path $localizationPath).Path
$sourceFiles = Get-ChildItem -Path EasyDownload -Recurse -File -Include *.cs,*.xaml |
    Where-Object { $_.FullName -ne $localizationFullPath }
$used = New-Object System.Collections.Generic.HashSet[string]
foreach ($file in $sourceFiles) {
    $text = Get-Content -LiteralPath $file.FullName -Raw
    foreach ($match in [regex]::Matches($text, 'L(?:\.Format)?\(\s*"(?<key>[A-Za-z][A-Za-z0-9]*)"', [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)) {
        [void]$used.Add($match.Groups["key"].Value)
    }
    foreach ($match in [regex]::Matches($text, '(?:\bL|\blocalization)\["(?<key>[A-Za-z][A-Za-z0-9]*)"\]', [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)) {
        [void]$used.Add($match.Groups["key"].Value)
    }
}

$combinedSource = ($sourceFiles | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw }) -join "`n"
foreach ($key in $defined) {
    if ($combinedSource.Contains("`"$key`"")) { [void]$used.Add($key) }
}

$missing = $used | Where-Object { $_ -notin $defined } | Sort-Object
$dead = $defined | Where-Object { $_ -notin $used } | Sort-Object
if ($missing.Count -gt 0) {
    throw "Missing localization keys: $($missing -join ', ')"
}
Write-Host "Localization check passed. Defined: $($defined.Count); used: $($used.Count); unused: $($dead.Count)."
if ($dead.Count -gt 0) { Write-Host "Unused keys (review): $($dead -join ', ')" }
