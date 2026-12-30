# Easy Download for Android

The `EasyDownload.Android` project is a compact native .NET for Android build.
It keeps the Windows application's visual hierarchy, Arabic/English layout,
download queue, progress, history, and accessibility-oriented live status
announcements.

## Features

- Direct HTTP/HTTPS downloads with pause, resume, cancellation, and retry.
- Foreground service and persistent progress notification.
- HTTP Range resume using a private partial file.
- Scoped Storage export to `Downloads/EasyDownload`.
- Arabic and English resources with RTL/LTR support.
- Download history and file sharing.
- No Python runtime, `yt-dlp`, FFmpeg, or third-party UI packages.

## Deliberate size trade-off

Media-site extraction is intentionally not bundled in the first Android build.
The Windows `yt-dlp.exe` cannot run on Android, while an embedded Python/yt-dlp
and FFmpeg solution would substantially increase the APK. Direct file downloads
remain fully available in the compact build.

## Build

Requirements: .NET 10 SDK, the `android` workload, an Android SDK, and JDK 17+.

```powershell
dotnet workload install android
powershell -ExecutionPolicy Bypass -File .\build-android.ps1
```

The APK is written to `dist\android\EasyDownload-Android-2.2.1.apk`.

## Stable signing

Release builds require a persistent keystore. Configure these repository secrets:

- `EASYDOWNLOAD_ANDROID_KEYSTORE_BASE64`
- `EASYDOWNLOAD_ANDROID_KEYSTORE_PASSWORD`
- `EASYDOWNLOAD_ANDROID_KEY_ALIAS`
- `EASYDOWNLOAD_ANDROID_KEY_PASSWORD`

The build script decodes the keystore only to the system temporary directory,
uses it for the Release APK, and deletes it when the build finishes. A keystore
inside the repository is rejected.

The Android `versionCode` is calculated from `ApplicationDisplayVersion` as
`major * 1,000,000 + minor * 1,000 + patch`, so `2.2.1` becomes `2002001`.

`build-android.ps1 -AllowDebugSigning` is intended only for local development;
GitHub Actions never uses that switch.

## Updates

The application checks `releases/latest` on startup without a token. It derives
the release version code from the tag and shows an update button when a newer
APK release exists.

## Persistence and accessibility

- Progress updates patch existing Android views instead of rebuilding the list.
- Queue JSON is persisted immediately for queue/state changes and at most once
  every five seconds while progress is changing.
- Paused partial downloads are stored under `FilesDir/downloads`, not the
  system-clearable cache.
- Available internal storage is checked before network streaming starts.
- Completed and canceled entries leave the active list; completed files can be
  opened from history.
- HTML and XHTML responses are rejected before they can be saved as files.
