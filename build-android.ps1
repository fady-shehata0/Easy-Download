[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",
    [string]$OutputDirectory = "dist\android",
    [switch]$AllowDebugSigning
)

$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "EasyDownload.Android\EasyDownload.Android.csproj"
$projectXml = [xml](Get-Content -LiteralPath $project)
$version = $projectXml.Project.PropertyGroup.ApplicationDisplayVersion | Select-Object -First 1

if ([string]::IsNullOrWhiteSpace($version)) {
    throw "ApplicationDisplayVersion was not found in the Android project."
}

$parts = $version.Split('-', 2)[0].Split('.')
if ($parts.Count -lt 2 -or $parts.Count -gt 3) {
    throw "ApplicationDisplayVersion must be major.minor[.patch]."
}
$major = [int]$parts[0]
$minor = [int]$parts[1]
$patch = if ($parts.Count -eq 3) { [int]$parts[2] } else { 0 }
$versionCode = ($major * 1000000) + ($minor * 1000) + $patch
Write-Host "Android version: $version (versionCode $versionCode)"

$temporaryKeyStore = $null
$output = Join-Path $PSScriptRoot $OutputDirectory
New-Item -ItemType Directory -Force -Path $output | Out-Null
$buildArguments = @(
    "build",
    $project,
    "-c",
    $Configuration,
    "--no-restore",
    "-p:AndroidPackageFormat=apk",
    "-p:ApplicationVersion=$versionCode"
)

try {
    if ($Configuration -eq "Release") {
        $keyStoreBase64 = $env:EASYDOWNLOAD_ANDROID_KEYSTORE_BASE64
        $keyStorePath = $env:EASYDOWNLOAD_ANDROID_KEYSTORE_PATH
        $keyStorePassword = $env:EASYDOWNLOAD_ANDROID_KEYSTORE_PASSWORD
        $keyAlias = $env:EASYDOWNLOAD_ANDROID_KEY_ALIAS
        $keyPassword = $env:EASYDOWNLOAD_ANDROID_KEY_PASSWORD

        if ([string]::IsNullOrWhiteSpace($keyStorePath) -and -not [string]::IsNullOrWhiteSpace($keyStoreBase64)) {
            $temporaryKeyStore = Join-Path ([IO.Path]::GetTempPath()) "EasyDownload-$([Guid]::NewGuid().ToString('N')).keystore"
            [IO.File]::WriteAllBytes($temporaryKeyStore, [Convert]::FromBase64String($keyStoreBase64))
            $keyStorePath = $temporaryKeyStore
        }

        $hasSigningData = -not [string]::IsNullOrWhiteSpace($keyStorePath) -and
            -not [string]::IsNullOrWhiteSpace($keyStorePassword) -and
            -not [string]::IsNullOrWhiteSpace($keyAlias) -and
            -not [string]::IsNullOrWhiteSpace($keyPassword)
        if (-not $hasSigningData) {
            if (-not $AllowDebugSigning) {
                throw "Release requires a stable keystore. Set EASYDOWNLOAD_ANDROID_KEYSTORE_BASE64/PATH, EASYDOWNLOAD_ANDROID_KEYSTORE_PASSWORD, EASYDOWNLOAD_ANDROID_KEY_ALIAS and EASYDOWNLOAD_ANDROID_KEY_PASSWORD."
            }
        }
        else {
            $resolvedKeyStore = (Resolve-Path -LiteralPath $keyStorePath).Path
            $repositoryRoot = (Resolve-Path -LiteralPath $PSScriptRoot).Path.TrimEnd('\')
            if ($resolvedKeyStore.StartsWith($repositoryRoot + "\", [StringComparison]::OrdinalIgnoreCase)) {
                throw "The Android keystore must be outside the repository."
            }
            $buildArguments += @(
                "-p:AndroidKeyStore=true"
                "-p:AndroidSigningKeyStore=$resolvedKeyStore"
                "-p:AndroidSigningStorePass=pass:$keyStorePassword"
                "-p:AndroidSigningKeyAlias=$keyAlias"
                "-p:AndroidSigningKeyPass=pass:$keyPassword"
            )
        }
    }

    dotnet restore $project
    if ($LASTEXITCODE -ne 0) {
        throw "Android restore failed."
    }
    foreach ($runtime in @(
        @{ Runtime = "android-arm64"; Abi = "arm64-v8a" },
        @{ Runtime = "android-x64"; Abi = "x86_64" }
    )) {
        $runtimeArguments = $buildArguments + "-r" + $runtime.Runtime
        dotnet @runtimeArguments
        if ($LASTEXITCODE -ne 0) {
            throw "Android build failed for $($runtime.Abi)."
        }

        $packageRoot = Join-Path $PSScriptRoot "EasyDownload.Android\bin\$Configuration\net10.0-android\$($runtime.Runtime)"
        $source = Get-ChildItem -LiteralPath $packageRoot -File -Filter "*-Signed.apk" |
            Sort-Object LastWriteTimeUtc -Descending |
            Select-Object -First 1
        if ($null -eq $source) {
            throw "The signed $($runtime.Abi) APK was not produced."
        }

        $destination = Join-Path $output "EasyDownload-Android-$version-$($runtime.Abi).apk"
        Copy-Item -LiteralPath $source.FullName -Destination $destination -Force
        $sizeMb = [math]::Round((Get-Item -LiteralPath $destination).Length / 1MB, 2)
        Write-Host "Android APK: $destination ($sizeMb MB)"
    }
}
finally {
    if ($null -ne $temporaryKeyStore -and (Test-Path -LiteralPath $temporaryKeyStore)) {
        Remove-Item -LiteralPath $temporaryKeyStore -Force
    }
}
