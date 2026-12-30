# Easy Download for Android

The `EasyDownload.Android` project is a full-featured native .NET for Android build.
It keeps the Windows application's visual hierarchy, Arabic/English layout,
download queue, progress, history, and accessibility-oriented live status
announcements.

## Features

- Direct HTTP/HTTPS downloads with pause, resume, cancellation, and retry.
- Foreground service and persistent progress notification.
- HTTP Range resume using a private partial file.
- Scoped Storage export to `Downloads/EasyDownload`.
- Arabic and English resources with RTL/LTR support.
- Bottom navigation for Home, Downloads, Settings, and More.
- yt-dlp and FFmpeg media extraction for more than 1000 sites.
- Video/audio quality selection and in-app stable yt-dlp engine updates.
- Downloaded-file open, share, delete, and long-press actions.
- Rich language, folder, quality, theme, large-text and accessibility settings.

## Size trade-off

Android media-site extraction requires an embedded Python runtime and FFmpeg.
The release script builds separate arm64-v8a and x86_64 APKs, so each device
receives only one native runtime instead of a universal APK containing both.

## Build

Requirements: .NET 10 SDK, the `android` workload, an Android SDK, and JDK 17+.

```powershell
dotnet workload install android
powershell -ExecutionPolicy Bypass -File .\build-android.ps1
```

The build writes ABI-specific APKs:

- `dist\android\EasyDownload-Android-2.3.0-arm64-v8a.apk`
- `dist\android\EasyDownload-Android-2.3.0-x86_64.apk`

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
The same calculation makes `2.3.0` become `2003000`.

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
