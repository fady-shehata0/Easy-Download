param(
    [string]$Owner = "fady-shehata0",
    [string]$Repo = "Easy-Download",
    [switch]$SkipPush,
    [switch]$CreateRelease
)

$ErrorActionPreference = "Stop"
Set-Location (Split-Path -Parent $PSScriptRoot)

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
    throw "GitHub CLI (gh) is required. Install it from https://cli.github.com then run: gh auth login"
}

gh auth status *> $null
if ($LASTEXITCODE -ne 0) {
    throw "GitHub CLI is not authenticated. Run: gh auth login"
}

$version = ([xml](Get-Content "EasyDownload\EasyDownload.csproj")).Project.PropertyGroup.Version | Select-Object -First 1
$tag = "v$version"
$remoteUrl = "https://github.com/$Owner/$Repo.git"

if (-not (git remote get-url origin 2>$null)) {
    git remote add origin $remoteUrl
} else {
    git remote set-url origin $remoteUrl
}

gh repo view "$Owner/$Repo" *> $null
if ($LASTEXITCODE -ne 0) {
    Write-Host "Creating repository $Owner/$Repo ..."
    gh repo create "$Owner/$Repo" --public --description "إيزي داونلود - التنزيل السهل | Easy Download - Windows media downloader (WPF, .NET 8)" --source . --remote origin --push
    if ($LASTEXITCODE -ne 0) { throw "Failed to create repository." }
    $SkipPush = $true
}

if (-not $SkipPush) {
    git push -u origin HEAD
    if ($LASTEXITCODE -ne 0) { throw "git push failed." }
    git push origin --tags
}

if ($CreateRelease) {
    $installer = "installer-output\EasyDownload-Setup-$version.exe"
    $portable = "release-assets\EasyDownload-Portable-$version.zip"
    if (-not (Test-Path $installer)) {
        throw "Installer not found: $installer. Run .\build-csharp.ps1 first."
    }
    if (-not (Test-Path $portable)) {
        New-Item -ItemType Directory -Force -Path "release-assets" | Out-Null
        Compress-Archive -Path dist-csharp\EasyDownload.exe, dist-csharp\yt-dlp.exe, dist-csharp\ffmpeg.exe, LICENSE.txt -DestinationPath $portable -Force
    }
    $notes = "إيزي داونلود - التنزيل السهل $version`n`n- المثبّت: EasyDownload-Setup-$version.exe`n- النسخة المحمولة: EasyDownload-Portable-$version.zip"
    gh release view $tag --repo "$Owner/$Repo" *> $null
    if ($LASTEXITCODE -eq 0) {
        gh release upload $tag $installer, $portable, "LICENSE.txt" --repo "$Owner/$Repo" --clobber
    } else {
        gh release create $tag $installer, $portable, "LICENSE.txt" --repo "$Owner/$Repo" --title "إيزي داونلود - التنزيل السهل $tag" --notes $notes
    }
}

Write-Host "Done: https://github.com/$Owner/$Repo"
