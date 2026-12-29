param(
    [switch]$SkipInstaller
)

$ErrorActionPreference = "Stop"

Set-Location $PSScriptRoot

$outputDirectory = Join-Path $PSScriptRoot "dist-csharp"
$installerDirectory = Join-Path $PSScriptRoot "installer-output"
$projectPath = Join-Path $PSScriptRoot "EasyDownload\EasyDownload.csproj"
$ytDlpVersion = "2026.12.12"
$ytDlpExpectedHash = "4ecf269cf8d492df9a1e5c8b52658a2b531bb18cb7739045229707fa3d8c76b6"
$ffmpegVersion = "9.1"
$ffmpegExpectedHash = "b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd"

$projectXml = [xml](Get-Content -LiteralPath $projectPath -Raw)
$versionNode = $projectXml.SelectSingleNode("/Project/PropertyGroup/Version")
if ($null -eq $versionNode -or [string]::IsNullOrWhiteSpace($versionNode.InnerText)) {
    throw "The project Version property was not found in $projectPath."
}
$appVersion = $versionNode.InnerText.Trim()
if (-not ($appVersion -match '^\d+\.\d+\.\d+(?:\.\d+)?$')) {
    throw "The project Version '$appVersion' is not a valid numeric version."
}

function Sign-Binary {
    param([Parameter(Mandatory = $true)][string]$Path)

    $certificateBase64 = $env:EASYDOWNLOAD_CERT_PFX_BASE64
    $certificatePassword = $env:EASYDOWNLOAD_CERT_PASSWORD
    if ([string]::IsNullOrWhiteSpace($certificateBase64)) {
        if ($env:EASYDOWNLOAD_REQUIRE_SIGNING -eq "1") { throw "A signing certificate is required for this release." }
        return
    }
    if ([string]::IsNullOrWhiteSpace($certificatePassword)) { throw "EASYDOWNLOAD_CERT_PASSWORD is required." }
    $signtool = (Get-Command signtool.exe -ErrorAction SilentlyContinue).Source
    if ([string]::IsNullOrWhiteSpace($signtool)) { throw "signtool.exe was not found." }
    $certificatePath = Join-Path ([IO.Path]::GetTempPath()) ("EasyDownload-" + [guid]::NewGuid().ToString("N") + ".pfx")
    try {
        [IO.File]::WriteAllBytes($certificatePath, [Convert]::FromBase64String($certificateBase64))
        & $signtool sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 /f $certificatePath /p $certificatePassword $Path
        if ($LASTEXITCODE -ne 0) { throw "Signing failed for $Path." }
    } finally {
        Remove-Item -LiteralPath $certificatePath -Force -ErrorAction SilentlyContinue
    }
}

# Stop a running instance so files in dist-csharp are not locked.
Get-Process -Name "EasyDownload", "SimpleDownloader" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400

$publishArguments = @(
    "publish",
    $projectPath,
    "--configuration", "Release",
    "--runtime", "win-x64",
    "--self-contained", "true",
    "--output", $outputDirectory,
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-p:EnableCompressionInSingleFile=true",
    "-p:DebugSymbols=false",
    "-p:DebugType=None"
)

& dotnet @publishArguments
if ($LASTEXITCODE -ne 0) {
    throw "The C# publish failed with exit code $LASTEXITCODE."
}

$executable = Join-Path $outputDirectory "EasyDownload.exe"
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    throw "The executable was not created: $executable"
}
Sign-Binary -Path $executable

# Remove leftover files from previous builds.
foreach ($old in @("SimpleDownloader.exe", "SimpleDownloader.pdb", "EasyDownload.pdb", "EasyDownload.dll", "EasyDownload.deps.json", "EasyDownload.runtimeconfig.json")) {
    $oldPath = Join-Path $outputDirectory $old
    if (Test-Path -LiteralPath $oldPath -PathType Leaf) {
        Remove-Item -LiteralPath $oldPath -Force -ErrorAction SilentlyContinue
    }
}

# --- yt-dlp engine (placed beside the app so end users do not fetch it) ---
$ytDlpPath = Join-Path $outputDirectory "yt-dlp.exe"
if (-not (Test-Path -LiteralPath $ytDlpPath -PathType Leaf) -or
    ((Get-FileHash -LiteralPath $ytDlpPath -Algorithm SHA256).Hash.ToLowerInvariant() -ne $ytDlpExpectedHash)) {
    Write-Host "Downloading yt-dlp engine ($ytDlpVersion)..."
    $url = "https://github.com/yt-dlp/yt-dlp/releases/download/$ytDlpVersion/yt-dlp.exe"
    $tmp = Join-Path $env:TEMP "yt-dlp.exe.download"
    $previousProgressPreference = $ProgressPreference
    $ProgressPreference = "SilentlyContinue"
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    try {
        Invoke-WebRequest -Uri $url -OutFile $tmp
    } finally {
        $ProgressPreference = $previousProgressPreference
    }
    $hash = (Get-FileHash -LiteralPath $tmp -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($hash -ne $ytDlpExpectedHash) {
        Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
        throw "The downloaded yt-dlp.exe failed SHA-256 verification."
    }
    Move-Item -LiteralPath $tmp -Destination $ytDlpPath -Force
    Write-Host "yt-dlp placed at: $ytDlpPath"
} else {
    Write-Host "yt-dlp already present: $ytDlpPath"
}

# --- FFmpeg (placed beside the app for merging video/audio and audio conversion) ---
$ffmpegPath = Join-Path $outputDirectory "ffmpeg.exe"
$ffmpegVersionPath = Join-Path $outputDirectory "ffmpeg-version.txt"
$ffmpegVersionMatches = (Test-Path -LiteralPath $ffmpegVersionPath -PathType Leaf) -and
    ((Get-Content -LiteralPath $ffmpegVersionPath -Raw).Trim() -eq $ffmpegVersion)
if ((Test-Path -LiteralPath $ffmpegPath -PathType Leaf) -and $ffmpegVersionMatches) {
    Write-Host "FFmpeg $ffmpegVersion already present: $ffmpegPath"
} else {
    Write-Host "Downloading FFmpeg $ffmpegVersion..."
    $ffmpegZip = Join-Path $env:TEMP "ffmpeg-essentials.zip"
    $ffmpegExtract = Join-Path $env:TEMP "ffmpeg-essentials-extract"
    try {
        $url = "https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-$ffmpegVersion-essentials_build.zip"
        $previousProgressPreference = $ProgressPreference
        $ProgressPreference = "SilentlyContinue"
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        try {
            Invoke-WebRequest -Uri $url -OutFile $ffmpegZip
        } finally {
            $ProgressPreference = $previousProgressPreference
        }
        $hash = (Get-FileHash -LiteralPath $ffmpegZip -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($hash -ne $ffmpegExpectedHash) {
            throw "The downloaded FFmpeg archive failed SHA-256 verification."
        }
        if (Test-Path $ffmpegExtract) { Remove-Item $ffmpegExtract -Recurse -Force }
        Expand-Archive -LiteralPath $ffmpegZip -DestinationPath $ffmpegExtract -Force
        $found = Get-ChildItem -Path $ffmpegExtract -Recurse -Filter "ffmpeg.exe" | Select-Object -First 1
        if ($null -ne $found) {
            Copy-Item -LiteralPath $found.FullName -Destination $ffmpegPath -Force
            Set-Content -LiteralPath $ffmpegVersionPath -Value $ffmpegVersion -Encoding ascii
            Write-Host "FFmpeg placed at: $ffmpegPath"
        } else {
            throw "ffmpeg.exe not found inside the downloaded archive."
        }
    } catch {
        throw "FFmpeg download failed: $($_.Exception.Message)"
    } finally {
        if (Test-Path $ffmpegZip) { Remove-Item $ffmpegZip -Force -ErrorAction SilentlyContinue }
        if (Test-Path $ffmpegExtract) { Remove-Item $ffmpegExtract -Recurse -Force -ErrorAction SilentlyContinue }
}
}

# --- Inno Setup installer ---
if (-not $SkipInstaller) {
    $isccCandidates = @(
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe",
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 7\ISCC.exe"),
        "C:\Program Files (x86)\Inno Setup 7\ISCC.exe"
    )
    $iscc = $isccCandidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    if ($null -ne $iscc) {
        $issFile = Join-Path $PSScriptRoot "installer.iss"
        if (Test-Path -LiteralPath $installerDirectory) { Remove-Item -LiteralPath $installerDirectory -Recurse -Force }
        Write-Host "Building installer with: $iscc"
        & $iscc "/DMyAppVersion=$appVersion" $issFile
        if ($LASTEXITCODE -ne 0) {
            throw "Inno Setup failed with exit code $LASTEXITCODE."
        }
        $installer = Get-ChildItem -LiteralPath $installerDirectory -Filter "EasyDownload-Setup-$appVersion.exe" -File | Select-Object -First 1
        if ($null -ne $installer) { Sign-Binary -Path $installer.FullName }
        Get-ChildItem -LiteralPath $installerDirectory | Select-Object Name, Length
    } else {
        Write-Warning "Inno Setup 6 was not found. Install it (winget install JRSoftware.InnoSetup) then run this script again to build the installer."
    }
}

Write-Host "`nFiles in dist-csharp:"
Get-ChildItem -LiteralPath $outputDirectory | Select-Object Name, Length | Format-Table -AutoSize
Get-FileHash -LiteralPath $executable -Algorithm SHA256
