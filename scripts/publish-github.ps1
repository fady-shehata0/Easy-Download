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
$description = "إيزي داونلود - التنزيل السهل | Easy Download - accessible Windows media downloader (WPF, .NET 8, yt-dlp, FFmpeg)"
$homepage = "https://github.com/$Owner/$Repo/releases"
$topics = @(
    "wpf", "csharp", "dotnet", "dotnet8", "windows", "desktop-application",
    "media-downloader", "youtube-downloader", "soundcloud", "yt-dlp", "ffmpeg",
    "accessibility", "screen-reader", "nvda", "arabic", "rtl", "inno-setup"
)

function Test-RepoExists {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    gh repo view "$Owner/$Repo" *> $null
    $code = $LASTEXITCODE
    $ErrorActionPreference = $previous
    return ($code -eq 0)
}

function Test-ReleaseExists([string]$Tag) {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    gh release view $Tag --repo "$Owner/$Repo" *> $null
    $code = $LASTEXITCODE
    $ErrorActionPreference = $previous
    return ($code -eq 0)
}

if (-not (git remote get-url origin 2>$null)) {
    git remote add origin $remoteUrl
} else {
    git remote set-url origin $remoteUrl
}

if (-not (Test-RepoExists)) {
    Write-Host "Creating public repository $Owner/$Repo ..."
    gh repo create "$Owner/$Repo" --public --description $description --homepage $homepage --source . --remote origin
    if ($LASTEXITCODE -ne 0) { throw "Failed to create repository." }
}

$topicArgs = @()
foreach ($topic in $topics) { $topicArgs += @("--add-topic", $topic) }
gh repo edit "$Owner/$Repo" --description $description --homepage $homepage @topicArgs
if ($LASTEXITCODE -ne 0) { Write-Warning "Repository was not fully updated (description/topics)." }

if (-not $SkipPush) {
    git push -u origin HEAD
    if ($LASTEXITCODE -ne 0) { throw "git push failed. Make sure GitHub CLI has the 'workflow' scope: gh auth refresh -h github.com -s workflow" }
    git push origin --tags
    if ($LASTEXITCODE -ne 0) { throw "git push --tags failed." }
}

if ($CreateRelease) {
    $installer = "installer-output\EasyDownload-Setup-$version.exe"
    $portable = "release-assets\EasyDownload-Portable-$version.zip"
    $releaseInstaller = "release-assets\EasyDownload-Setup-$version.exe"
    $releaseLicense = "release-assets\LICENSE.txt"
    $checksums = "release-assets\SHA256SUMS.txt"
    if (-not (Test-Path -LiteralPath $installer)) {
        throw "Installer not found: $installer. Run .\build-csharp.ps1 first."
    }
    New-Item -ItemType Directory -Force -Path "release-assets" | Out-Null
    $releaseFfmpegLicense = "release-assets\FFmpeg-LICENSE.txt"
    $releaseYtDlpLicense = "release-assets\yt-dlp-LICENSE.txt"
    if (-not (Test-Path -LiteralPath $portable)) {
        Compress-Archive -Path dist-csharp\EasyDownload.exe, dist-csharp\yt-dlp.exe, dist-csharp\ffmpeg.exe, LICENSE.txt, third-party-licenses -DestinationPath $portable -Force
    }
    Copy-Item -LiteralPath $installer -Destination $releaseInstaller -Force
    Copy-Item -LiteralPath "LICENSE.txt" -Destination $releaseLicense -Force
    Copy-Item -LiteralPath "third-party-licenses\FFmpeg-LICENSE.txt" -Destination $releaseFfmpegLicense -Force
    Copy-Item -LiteralPath "third-party-licenses\yt-dlp-LICENSE.txt" -Destination $releaseYtDlpLicense -Force
    $checksumLines = foreach ($file in @($releaseInstaller, $portable, $releaseLicense, $releaseFfmpegLicense, $releaseYtDlpLicense)) {
        $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $(Split-Path $file -Leaf)"
    }
    $checksumLines | Out-File -Encoding ascii $checksums

    $notesFile = "docs\release-notes-$tag.md"
    if (-not (Test-Path -LiteralPath $notesFile)) {
        $notesFile = "release-notes.md"
        $template = @'
## إيزي داونلود - التنزيل السهل {0}

- المثبّت: EasyDownload-Setup-{0}.exe (يدعم العربية والإنجليزية، ويتضمن yt-dlp و FFmpeg).
- النسخة المحمولة: EasyDownload-Portable-{0}.zip.
- بصمات التحقق: SHA256SUMS.txt.
- الترخيص: LICENSE.txt.

## Easy Download {0}

- Installer: EasyDownload-Setup-{0}.exe (bilingual, bundles yt-dlp and FFmpeg).
- Portable build: EasyDownload-Portable-{0}.zip.
- Checksums: SHA256SUMS.txt.
- License: LICENSE.txt.
'@
        $template -f $version | Out-File -Encoding utf8 $notesFile
    }

    $title = "إيزي داونلود - التنزيل السهل $tag"
    $assets = @($releaseInstaller, $portable, $releaseLicense, $releaseFfmpegLicense, $releaseYtDlpLicense, $checksums)
    if (Test-ReleaseExists $tag) {
        gh release upload $tag $assets --repo "$Owner/$Repo" --clobber
        if ($LASTEXITCODE -ne 0) { throw "Failed to upload release assets." }
        gh release edit $tag --repo "$Owner/$Repo" --title $title --notes-file $notesFile
        if ($LASTEXITCODE -ne 0) { throw "Failed to update release notes." }
    } else {
        gh release create $tag $assets --repo "$Owner/$Repo" --title $title --notes-file $notesFile
        if ($LASTEXITCODE -ne 0) { throw "Failed to create release." }
    }
}

Write-Host "Done: https://github.com/$Owner/$Repo"
