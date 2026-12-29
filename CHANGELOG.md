# سجل التغييرات | Changelog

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
