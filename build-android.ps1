[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",
    [string]$OutputDirectory = "dist\android"
)

$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "EasyDownload.Android\EasyDownload.Android.csproj"
$projectXml = [xml](Get-Content -LiteralPath $project)
$version = $projectXml.Project.PropertyGroup.ApplicationDisplayVersion | Select-Object -First 1

if ([string]::IsNullOrWhiteSpace($version)) {
    throw "ApplicationDisplayVersion was not found in the Android project."
}

dotnet restore $project
if ($LASTEXITCODE -ne 0) {
    throw "Android restore failed."
}

dotnet build $project -c $Configuration --no-restore -p:AndroidPackageFormat=apk
if ($LASTEXITCODE -ne 0) {
    throw "Android build failed."
}

$packageRoot = Join-Path $PSScriptRoot "EasyDownload.Android\bin\$Configuration\net10.0-android"
$source = Get-ChildItem -LiteralPath $packageRoot -File -Filter "*-Signed.apk" |
    Sort-Object LastWriteTimeUtc -Descending |
    Select-Object -First 1
if ($null -eq $source) {
    throw "The signed APK was not produced."
}

$output = Join-Path $PSScriptRoot $OutputDirectory
New-Item -ItemType Directory -Force -Path $output | Out-Null
$destination = Join-Path $output "EasyDownload-Android-$version.apk"
Copy-Item -LiteralPath $source.FullName -Destination $destination -Force
$sizeMb = [math]::Round((Get-Item -LiteralPath $destination).Length / 1MB, 2)
Write-Host "Android APK: $destination ($sizeMb MB)"
