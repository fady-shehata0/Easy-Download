param(
    [switch]$Silent
)

$ErrorActionPreference = "Stop"

if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
    throw "Windows Package Manager (winget) is not installed or is not available in PATH."
}

$arguments = @(
    "install",
    "--id", "FadyShehata.EasyDownload",
    "--exact",
    "--source", "winget",
    "--accept-package-agreements",
    "--accept-source-agreements",
    "--disable-interactivity"
)

if ($Silent) {
    $arguments += @("--silent")
}

& winget @arguments
if ($LASTEXITCODE -ne 0) {
    throw "WinGet installation failed with exit code $LASTEXITCODE. The package may still be pending approval in the WinGet Community repository."
}

Write-Host "Easy Download installed successfully."
