[CmdletBinding()]
param(
    [switch]$IncludeReleaseAssets
)

$ErrorActionPreference = "Stop"
$repositoryRoot = Split-Path $PSScriptRoot -Parent

$generatedDirectories = @(
    "EasyDownload\bin",
    "EasyDownload\obj",
    "EasyDownload.Tests\bin",
    "EasyDownload.Tests\obj",
    "EasyDownload.Tests\TestResults",
    "dist-csharp",
    "installer-output"
)

if ($IncludeReleaseAssets) {
    $generatedDirectories += "release-assets"
}

foreach ($relativePath in $generatedDirectories) {
    $path = Join-Path $repositoryRoot $relativePath
    if (Test-Path -LiteralPath $path) {
        Remove-Item -LiteralPath $path -Recurse -Force
        Write-Host "Removed $relativePath"
    }
}

Write-Host "Repository build outputs cleaned."
if (-not $IncludeReleaseAssets) {
    Write-Host "Run with -IncludeReleaseAssets to also remove release-assets."
}
