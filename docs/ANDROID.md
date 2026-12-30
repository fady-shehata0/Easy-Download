# Easy Download for Android

The `EasyDownload.Android` project is a full-featured native .NET for Android build.
It keeps the Windows application's visual hierarchy, Arabic/English layout,
download queue, progress, history, and accessibility-oriented live status
announcements.

## Features

- Direct HTTPS downloads with pause, resume, cancellation, and retry. Plain
  `http://` file links are blocked by Android's cleartext policy and get a
  message asking for the `https` version.
- Foreground service and persistent progress notification.
- HTTP Range resume using a private partial file.
- Scoped Storage export to `Downloads/EasyDownload`.
- Arabic and English resources with RTL/LTR support.
- Bottom navigation for Home, Downloads, Settings, and More.
- yt-dlp and FFmpeg media extraction for the sites yt-dlp supports (some need
  signing in, which the app does not offer).
- Video/audio quality selection and in-app stable yt-dlp engine updates.
- Downloaded-file open, share, delete, and long-press actions.
- Rich language, folder, quality, theme, large-text and accessibility settings.

## Size trade-off

Android media-site extraction requires an embedded Python runtime and FFmpeg.
The release script builds separate arm64-v8a and x86_64 APKs, so each device
receives only one native runtime instead of a universal APK containing both.
arm64-v8a is for most phones; x86_64 is mainly for emulators. 32-bit phones are
not supported. The app uses `TrimMode=partial` to avoid trimming code the Java
bindings reach by reflection.

## Source layout

`EasyDownload.Android/Core` holds platform-independent logic (versions, update
check, file names, format selection, error messages). It is also compiled into
`EasyDownload.Tests`:

```powershell
dotnet test EasyDownload.Tests\EasyDownload.Tests.csproj -c Release
```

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
GitHub Actions never uses that switch. A debug-signed APK cannot be installed
over a release-signed one.

## Updates

The application checks on startup without a token. It reads the version from the
redirect of `github.com/.../releases/latest` (not subject to the API rate
limit), confirms the APK for the device's processor exists, and falls back to the
GitHub API. A manual check reports failure instead of claiming the app is up to
date.

## Storage, persistence and accessibility

- yt-dlp writes into `getExternalFilesDir()/media/<job>`; the finished file is
  published to `Downloads/<folder>` through MediaStore and the work folder is
  deleted.
- Direct partial downloads are stored under `FilesDir/downloads`, not the
  system-clearable cache, and free space is checked before streaming.
- Progress updates patch existing Android views instead of rebuilding the list.
- Queue JSON is persisted immediately for queue/state changes and at most once
  every five seconds while progress is changing.
- Downloads interrupted by the app closing return as paused with a resume
  button; nothing restarts by itself after a reboot.
- Completed and canceled entries leave the active list; completed files can be
  opened from history.
- HTML and XHTML responses are rejected before they can be saved as files.
- State changes are announced once through a polite live region; progress
  percentages are not announced.
