# Architecture — Easy Download 2.1

Easy Download is a single-process WPF desktop application targeting `net8.0-windows` (win-x64). It has no third-party NuGet dependencies; all helper binaries are bundled beside the app.

## High-level components

```mermaid
flowchart LR
    UI[MainWindow / Settings / Help / History] --> LS[DownloadService]
    UI --> US[UpdateService]
    UI --> TS[ThemeService + Localization]
    LS --> YT[yt-dlp.exe]
    LS --> FF[ffmpeg.exe]
    LS --> HTTP[HttpClient - direct links]
    US --> GH[GitHub Releases API]
    UI --> CFG[(%AppData%\\EasyDownload\\settings.json & history.json)]
```

### UI layer

| File | Responsibility |
|---|---|
| `MainWindow.xaml(.cs)` | Home view, download view, side download list, menu bar, status bar, keyboard shortcuts, settings/history persistence, live announcements |
| `Views/SettingsWindow.xaml(.cs)` | Language, default format, theme, save folder, auto-start, history, update settings and installer download |
| `Views/HelpWindow.xaml(.cs)` | How-to (including accessibility and updates), About with arrow-navigable info/contact lists, license |
| `Views/HistoryWindow.xaml(.cs)` | Arrow-navigable accessible download history |
| `Controls/LiveTextBlock.cs` | `TextBlock` subclass with a custom automation peer that reports `AutomationLiveSetting` and raises `LiveRegionChanged` |
| `Services/ThemeService.cs` | Swaps dynamic resource brushes for light/dark themes |
| `Services/Localization.cs` | All Arabic/English UI strings, messages and license text |

### Download pipeline

```mermaid
flowchart TD
    A[Validate HTTP/HTTPS URL] --> B{Media site or direct link?}
    B -->|Direct| C[HttpClient GET with Range resume]
    B -->|Media site| D[yt-dlp with selected format selector]
    D --> E{Needs merge/extract?}
    E -->|Yes| F[ffmpeg merge or audio conversion]
    E -->|No| G[Final file]
    C --> G
    F --> G
    G --> H[Completed + history entry + live announcement]
```

- `DownloadService` processes a queue of `DownloadJob` instances. Only one job runs at a time; pause cancels the running process and keeps partial files for resume.
- `yt-dlp` progress is emitted with the custom `@@PROG@@` template and parsed for percent, size, remaining time and speed. High-frequency property changes are coalesced in `MainWindow` before touching the UI.
- Direct links are streamed with `HttpClient`; `Range` headers resume partial downloads when the server supports them.
- Helper lookup order: `%LocalAppData%\EasyDownload\tools`, the application directory, legacy `%LocalAppData%\SimpleDownloader\tools`, then `PATH`. Local application data is intentionally first so an engine update works for a standard Windows user without modifying Program Files.

### Accessibility design

1. **Live status region** — `StatusText` is a `LiveTextBlock` (`LiveSetting="Assertive"`). State transitions and completions call `Announce()`, which updates text/name and raises `LiveRegionChanged` through the custom peer.
2. **Non-spoken progress updates** — routine progress text uses `SetSilently()` so the status bar stays current without flooding the screen reader. Milestone announcements are throttled (at least 1.5 s apart, every 10%).
3. **On-demand status** — `F9` and «التنزيلات ← قراءة حالة التنزيل» announce the active or selected download; the menu item's accessible name carries the live status summary.
4. **Arrow-navigable lists** — download list rows, history rows and About info/contact rows are `ListBoxItem`s with `AutomationProperties.Name` bound to a full spoken summary. Focus is placed on the selected container (not just the ListBox) so Up/Down arrows work immediately.
5. **No focus dependency** — announcements are triggered by the download pipeline, not by keyboard focus, so users can keep working elsewhere while hearing start/stage/pause/resume/completion/failure/cancel events.

### Update flow

```mermaid
sequenceDiagram
    participant App
    participant API as GitHub API
    App->>API: GET /repos/fady-shehata0/Easy-Download/releases/latest
    API-->>App: tag_name, html_url, body, assets[]
    App->>App: Compare semantic versions with AppInfo.Version
    alt Newer version available
        App-->>App: Announce / show update in Settings
        App->>API: Download *Setup*.exe asset to Downloads
    else Up to date / no release
        App-->>App: Announce up-to-date or no release (manual check only)
    end
```

- Startup checks are silent unless an update is available.
- Manual checks are available from **Help → Check for updates…** and **Settings → Updates and GitHub**.
- `UpdateService` uses `HttpClient` with a 25 s timeout, a `User-Agent` header and `application/vnd.github+json` accept header. It handles 404 (no release / private repo) and network errors without crashing.
- Version tags are normalized (`v2.1.0` → `2.1.0`) and compared as `System.Version`.

### Configuration and migration

- New location: `%AppData%\EasyDownload\settings.json` and `history.json`.
- On first run, if a file is missing in the new folder but exists in `%AppData%\SimpleDownloader`, the legacy file is read automatically. Saving writes to the new location.
- JSON shape: save folder, language, auto-start, history, auto-update check, default format, zoom and theme.

### Build and release pipeline

1. `build-csharp.ps1` publishes `EasyDownload.csproj` as a self-contained single-file win-x64 executable with compression enabled.
2. It places `yt-dlp.exe` (version-pinned, SHA-256 verified) and `ffmpeg.exe` beside the executable.
3. Inno Setup compiles `installer.iss` using UTF-8 with BOM so Arabic text and license content render correctly.
4. GitHub Actions (`.github/workflows/build.yml`) runs the same script on `windows-latest`, builds the portable ZIP and installer, uploads artifacts, and creates/updates a GitHub Release when a `v*` tag is pushed.

## Android application

`EasyDownload.Android` is a native .NET for Android application rather than a
WPF compatibility layer or a MAUI wrapper. Keeping the UI and Android lifecycle
code directly on the platform avoids the additional framework and binary
footprint.

```mermaid
flowchart LR
    UI[MainActivity] --> CQ[DownloadCoordinator]
    UI --> FGS[DownloadForegroundService]
    CQ --> DS[DirectDownloadService]
    DS --> HTTP[HttpClient with Range resume]
    DS --> FS[AndroidFileStore / MediaStore]
    CQ --> JSON[(queue.json + history.json)]
```

- `MainActivity` provides the Arabic/English home, download cards, history,
  settings, file opening, update checks, and live status announcements.
- `DownloadForegroundService` keeps direct downloads active when the app moves
  to the background and reports progress through a persistent notification.
- `DirectDownloadService` streams resumable HTTP content to a durable
  `FilesDir` partial file, verifies the response content type and available
  space, then publishes it to `Downloads/EasyDownload`.
- Progress updates patch existing view references. JSON persistence uses
  generated metadata, writes state transitions immediately, and throttles
  progress-only writes to five seconds.
- `AppUpdateService` checks GitHub Releases and derives a comparable
  `versionCode` from the latest version tag.
- Release `versionCode` is derived by `build-android.ps1`. GitHub Actions signs
  with a persistent keystore secret stored only in runner temporary storage.
- The initial Android target supports direct files only. Python, yt-dlp and
  FFmpeg are supplied by the `EasyDownload.YtDlp.Binding` project. The binding
  exposes progress, cancellation, version queries and stable engine updates.
- Release builds are split by ABI so Python, yt-dlp and FFmpeg ship once per
  device rather than in a universal package containing both native runtimes.
