# سجل التغييرات | Changelog

## 2.6.0 — 2027-01-01

### Modern electronic sounds (Windows)
- Replaced all 14 built-in event sounds with new 44.1 kHz stereo electronic sounds: warm pads, FM bells, plucks, air sweeps, and soft reverb tails, mastered to an even level.
- Kept all preset IDs, filenames, per-event tabs, volume scaling, and sequential playback.

### Review fixes
- Closing from **File → Exit** or the tray menu now asks for confirmation and cancels active downloads before exit, instead of skipping the normal exit flow.
- The **All downloads** window now shows history statuses in the current app language and rebuilds folder branches cleanly after removing a job.
- Added **Remove from list** to the tree context menu for active jobs.

## 2.5.0 — 2027-01-01

### Event Sounds (Windows)
- Added expressive application event sounds for app open/close, link detected/copied, link pasted, link verified, download started, download completed, and download failed.
- Added 14 built-in synthesized WAV chimes across every event, with per-event enable/disable, preset selection, custom WAV file support, master mute, a 0–100 volume control, and reset to defaults.
- Added an accessible **Sounds** section in Settings with per-event **Test** buttons and screen-reader labels, a **View → Toggle event sounds** menu command, and persistence in `settings.json`.
- Added sound service unit tests (normalization, cloning, volume scaling) bringing the suite to **187 passing tests**.

### Download integrity and reliability
- Verify the received byte count before marking a download complete, rejecting truncated transfers.
- Reject HTML pages and other mismatched content returned for a file extension instead of saving them as downloads.
- Fail media downloads when `yt-dlp` exits without producing an output file.
- Validate resume responses with `If-Range` and `Content-Range` offset checks before appending data.
- Treat HTTP 416 as complete only when the total size matches the local file; otherwise restart cleanly.

## 2.4.0 — 2026-12-31

### General Download Manager (Windows)
- Transformed the desktop application into a general-purpose download manager for archives, images, documents, programs, video, audio, and other files.
- Moved format/quality selection to occur **after** verifying and inspecting the link: direct files download in their original format with optional renaming, while media links and playlists reveal format and quality options (with detected video qualities).
- Added automatic category-based subfolder creation and routing (`فيديو / Videos`, `صوتيات / Audio`, `صور / Images`, `ملفات مضغوطة / Archives`, `مستندات / Documents`, `برامج / Programs`, `أخرى / Other`), saving straight into existing folders when already present, with a toggle in Settings and manual folder override per download.
- Added a persistent, thread-safe error log (`%LocalAppData%\EasyDownload\logs\error-history.json` + daily `.log` files) with a dedicated accessible **Error Log** window (`Ctrl+L` / **Downloads → Error log...**) supporting search, level filtering, technical details, copy, text export, open logs folder, and clear.
- Added dashboard stats (active, completed, logged errors), quick-access category folder cards on the home screen, category badges, and status/category filtering in the side download list.
- Added the application icon (`app.ico`) to the remaining utility windows (`ExceptionWindow` and `TechnicalDetailsWindow`) and updated installer metadata.
- Expanded unit tests to 158 passing cases covering categorization, folder creation/reuse, MIME extensions, media inspection, error log persistence/export/clear, and queue persistence.

## غير منشور — مرشح 2.3.1 | Unreleased

### Android hardening
- Media downloads are written to the app's own external folder and then published to Downloads/EasyDownload through MediaStore, fixing permission failures on Android 11+.
- Arabic and other non-ASCII titles are kept; names are limited by byte length.
- The update check reads the `releases/latest` redirect without a token, falls back to the API, and reports failures instead of "up to date".
- Partial trimming instead of full trimming.
- TalkBack: labelled inputs, button descriptions, hidden decorative images, single start/completion/failure announcements, stable list focus and announced settings changes.
- Every failure shows a localized message with a next step; raw exception and yt-dlp text is never shown.
- Fixed paused or canceled media downloads being marked as failed and queued jobs being stranded; downloads interrupted by the app closing are reported and can be resumed.
- Release notes explain which APK to install and why it is large; the release workflow now finds the notes file.

## 2.3.0 — 2026-12-30

### Android professional workspace
- Added four-tab navigation for Home, Downloads, Settings, and More.
- Integrated yt-dlp plus FFmpeg for video/audio downloads from 1000+ sites, including quality selection and in-app engine updates.
- Added rich settings for language, custom Downloads subfolder, default format, visual mode, large text, button descriptions and app updates.
- Added file management for opening, sharing and deleting completed files, including long-press actions.
- Split release APKs by ABI to keep Python/FFmpeg support practical for device installation.

## 2.2.1 — 2026-12-30

### Android
- Fixed the startup crash caused by missing toolbar-button layout dimensions.
- Reused download cards during progress updates and throttled queue persistence to five seconds.
- Moved resumable partial files from clearable cache to `FilesDir`, with a free-space check before streaming.
- Added stable-keystore Release signing, automatically calculated `versionCode`, HTML-response rejection, update checks and history file opening.
- Moved completed and canceled jobs out of the active list without discarding their history.

## 2.2.0 — 2026-12-30

### Accessibility and reliability
- Progress announcements are polite and configurable; completion, failure, pause, resume and cancellation remain assertive.
- Playlist multi-selection now survives arrow navigation and exposes non-interactive selection state.
- Download rows use stable names and throttled status, with keyboard file/folder actions and list removal.
- Download queues persist between sessions, and clipboard URL history stores only capped hashes.
- Windows high-contrast mode is honored at startup and when changed while the app is running.

### Downloads and updates
- Added browser-cookie selection, modern yt-dlp error translations, richer playlist duration estimates, network retries and 15-second probes.
- Direct-download filenames decode RFC 5987 names and use safe fallbacks.
- App and engine updates use clearer rate-limit, hash, backup-integrity, file-lock and elevation messages.
- Installer launch now requires a second post-verification confirmation and a clean application shutdown.

### Build, tests and diagnostics
- Added tag/version validation, least-privilege CI permissions, NuGet caching, formatting, localization and nullable quality gates.
- Expanded the test suite to 90 cases covering announcements, queueing, persistence, naming, resume policy, browser cookies and clipboard privacy.
- Added exception-log retention, system diagnostics copying, and an in-app log-folder action.
- Added an accessibility release matrix. A manual NVDA/Narrator session is still required before the next tagged release.

## 2.1.1 — 2026-12-29

### Build & Release Hardening
- FFmpeg is pinned to a specific build and verified by SHA-256 before the build continues.
- The csproj `<Version>` is the single source for application and installer versioning.
- Added global exception handlers with logs under `%LOCALAPPDATA%\EasyDownload\logs` and an accessible copy-details window.
- Update checks now reject releases without a Setup `.exe` asset instead of downloading an arbitrary executable.
- Release 2.1.1 is built from the final commit and tagged after all fixes.

### yt-dlp Engine
- The engine update target is `%LOCALAPPDATA%\EasyDownload\tools\yt-dlp.exe`, with the backup beside it.
- User tools directory is checked before the application base directory.
- Permission and disk errors now show specific Arabic/English messages.

### Errors, Playlists & Accessibility
- Added HTTP 401/403 access-denied translation and removed 429 from network-error matching.
- Playlist metadata is fetched only when the URL has a playlist hint.
- Playlist rows use bound accessible names and a responsive name/duration grid.
- Clipboard banner strings are localized; deactivation hides the banner without marking the URL handled.
- Technical-details copy now announces «تم النسخ / Copied» by screen reader.
- Accessibility test matrix remains untested until real NVDA/Narrator sessions are completed.

## 2.1.0 — 2026-12-29

### Accessibility
- Added a reliable UIA live region (`LiveTextBlock`) and immediate announcements for download start, stage changes (merging/extracting), pause, resume, completion (with saved folder), failure, and cancellation — without moving focus.
- Added `F9` / «التنزيلات ← قراءة حالة التنزيل» to read the current download status at any time, plus a dynamic accessible name on the menu item.
- Download list rows now expose a full accessible summary (name, format, status, progress, size, remaining, speed) and announce each row while moving with arrow keys.
- History window rebuilt as an arrow-navigable accessible list; About data rows and contact links are arrow-navigable with Enter/double-click to open.
- Focus moves to the download controls when a download starts; engine progress events are coalesced before updating the UI.

### Updates & GitHub
- Added GitHub Releases update checks (`UpdateService`) with a new Updates section in Settings: automatic check on startup, manual check, installer download with progress, releases page, and repository link.
- Added «التحقق من التحديثات...» and «مستودع البرنامج على GitHub» to the Help menu.
- Added developer contact details (Facebook `fb.com/fady.shehata.eg`, Telegram `t.me/fady_shehata`) in About and the license.

### Naming & Project
- Renamed the project, namespace, solution folder and assembly to the main brand: **EasyDownload** (`Easy Download - إيزي داونلود`).
- Renamed settings/history folder to `%AppData%\EasyDownload` with automatic migration from the legacy folder.
- Updated window title and metadata to «إيزي داونلود - التنزيل السهل».
- Cleaned the repository for GitHub: removed legacy Python version and build artifacts, added `.gitignore`, bilingual README, GitHub Actions build/release workflow, and `scripts/publish-github.ps1`.
- Installer 2.1.0 rebuilt with proper Arabic UTF-8 text, GitHub URLs, bilingual license page, and desktop shortcut.
- Portfolio-ready documentation: bilingual README with application screenshots, architecture guide (`docs/ARCHITECTURE.md`), contributing guide, security policy, and GitHub issue templates.

## 2.0.0 — 2026-12-29
- Rebranded to «إيزي داونلود - التنزيل السهل» with new icon and gradient UI.
- Added format selection: MP4 best/1080p/720p/480p/360p, MP3, M4A, WAV, original audio.
- Added light/dark themes, UI zoom, fullscreen, drag & drop links, bilingual license agreement, About tab with developer bio and links, and Inno Setup installer.
