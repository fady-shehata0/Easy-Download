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

The APK is written to `dist\android\EasyDownload-Android-2.2.0.apk`.

The repository workflow emits an installable development-signed sideload APK.
Configure a private release keystore before distributing through an app store.
