<div align="center">

<img src="EasyDownload/Assets/logo.png" alt="Easy Download logo" width="120" />

# إيزي داونلود — التنزيل السهل
### Easy Download — Simple Downloading

**A professional, accessible Windows media downloader built with C# 12, WPF and .NET 8.**

[![Build](https://github.com/fady-shehata0/Easy-Download/actions/workflows/build.yml/badge.svg)](https://github.com/fady-shehata0/Easy-Download/actions/workflows/build.yml)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078D6?logo=windows&logoColor=white)](https://github.com/fady-shehata0/Easy-Download/releases)
[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![UI](https://img.shields.io/badge/UI-WPF-2F81F7)](https://learn.microsoft.com/dotnet/desktop/wpf/)
[![Accessibility](https://img.shields.io/badge/accessibility-NVDA%20%2F%20Narrator-22C55E)](#العربية)
[![License](https://img.shields.io/badge/license-see%20LICENSE.txt-lightgrey)](LICENSE.txt)
[![GitHub release](https://img.shields.io/github/v/release/fady-shehata0/Easy-Download?color=2F81F7)](https://github.com/fady-shehata0/Easy-Download/releases)

[English](#english) · [العربية](#العربية) · [Build from source](#build-from-source) · [Author](#-المطور--author)

</div>

---

## 📸 لقطات من البرنامج | Screenshots

<p align="center">
  <img src="docs/screenshots/main-window.png" alt="Easy Download main window — completed download with side download list" width="92%" />
</p>

| Settings & GitHub updates | Download history | About & contact |
| :---: | :---: | :---: |
| <img src="docs/screenshots/settings-updates.png" alt="Settings window with GitHub updates section" /> | <img src="docs/screenshots/history.png" alt="Download history window" /> | <img src="docs/screenshots/about.png" alt="About window with developer links" /> |

---

## العربية

### عن البرنامج
**إيزي داونلود — التنزيل السهل** برنامج سطح مكتب احترافي لنظام Windows لتنزيل الفيديو والصوت من **YouTube** و **SoundCloud** وأكثر من **1000 موقع** عبر محرك `yt-dlp` المرفق، مع دعم كامل للروابط المباشرة عبر HTTP/HTTPS. مبني بلغة **C# 12** وتقنية **WPF** على **.NET 8**، ويُوزَّع كملف تنفيذي واحد مستقل (Self-contained) مع مثبّت Inno Setup يدعم العربية والإنجليزية.

- **المطور:** فادي شحاته (Fady Shehata)
- **الإصدار الحالي:** 2.1.0
- **الترخيص:** [LICENSE.txt](LICENSE.txt)
- **الكود:** الكود متاح للاطلاع، والاستخدام شخصي غير تجاري حسب الترخيص.
- **الإصدارات:** [github.com/fady-shehata0/Easy-Download/releases](https://github.com/fady-shehata0/Easy-Download/releases)

### المزايا الرئيسية

#### تنزيل احترافي
- فيديو MP4: أفضل جودة، 1080p، 720p، 480p، 360p.
- صوت: MP3 بجودة عالية، M4A، WAV، والصوت الأصلي بدون تحويل.
- محرك `yt-dlp.exe` وإضافة `ffmpeg.exe` مرفقان مع البرنامج والمثبّت.
- الروابط المباشرة تُنزَّل عبر `HttpClient` المدمج مع دعم الاستئناف (HTTP Range).
- قائمة انتظار، إيقاف مؤقت/استئناف/إلغاء/إعادة محاولة، وقائمة تنزيلات جانبية.

#### إمكانية الوصول
- **إعلانات فورية (UIA Live Regions):** حالة التنزيل تُقرأ تلقائياً عند البدء، تغيّر المرحلة، الإيقاف المؤقت، الاستئناف، الاكتمال (مع مجلد الحفظ)، الفشل، والإلغاء — دون الحاجة لنقل التركيز.
- **F9** أو «التنزيلات ← قراءة حالة التنزيل» لسماع الحالة في أي وقت.
- قائمة التنزيلات وسجل التنزيلات وبيانات «حول البرنامج» قوائم قابلة للتنقل بالأسهم مع أسماء وصولية كاملة لكل سطر.
- شريط حالة دائم يعرض ملخص التنزيل الحالي أو آخر تنزيل.
- دعم كامل للوحة المفاتيح والأسطرة (Screen Reader) واتجاه RTL/LTR.

### جدول اختبارات الإتاحة

| الميزة | الاختبار | NVDA | Narrator | الحالة |
|---|---|---|---|---|
| الإعلان عند بدء التنزيل | بدء تنزيل والتحقق من إعلان البداية دون نقل التركيز | لم يُختبر | لم يُختبر | لم يُختبر |
| تغيّر المرحلة | بدء تنزيل ومراقبة إعلان تغيّر Resolving/Downloading/Merging | لم يُختبر | لم يُختبر | لم يُختبر |
| الإيقاف المؤقت | إيقاف تنزيل والتحقق من إعلان الإيقاف المؤقت | لم يُختبر | لم يُختبر | لم يُختبر |
| الاكتمال | إكمال تنزيل والتحقق من إعلان الاكتمال ومجلد الحفظ | لم يُختبر | لم يُختبر | لم يُختبر |
| الفشل | إنشاء فشل معروف والتحقق من الرسالة المفهومة وإعلانها | لم يُختبر | لم يُختبر | لم يُختبر |
| قراءة الحالة بـ F9 | الضغط على F9 والتحقق من قراءة الحالة الحالية | لم يُختبر | لم يُختبر | لم يُختبر |
| التنقل في قائمة التنزيلات | التنقل بالأسهم والتحقق من اسم كل سطر وحالته وتقدمه | لم يُختبر | لم يُختبر | لم يُختبر |
| السجل | فتح السجل والتنقل بالأسهم والتحقق من قراءة الصفوف | لم يُختبر | لم يُختبر | لم يُختبر |
| شاشة الإعدادات | فتح الإعدادات والتنقل بالتاب والتحقق من أسماء الحقول والأزرار | لم يُختبر | لم يُختبر | لم يُختبر |
| شاشة الترحيب | فتح الترحيب أول تشغيل والتحقق من تركيز العنوان وتنقل الخطوات والاختصارات | لم يُختبر | لم يُختبر | لم يُختبر |
| اختيار قائمة التشغيل | فتح قائمة 10 فيديوهات واختيار الثالث فقط والتحقق من الإعلان والتنقل والمسافة | لم يُختبر | لم يُختبر | لم يُختبر |
| رسائل الخطأ | تشغيل حالات خطأ معروفة والتحقق من الرسالة المفهومة والتفاصيل الفنية الاختيارية | لم يُختبر | لم يُختبر | لم يُختبر |

> يُحدَّث هذا الجدول يدوياً بعد كل إصدار.

#### الواجهة والتخصيص
- واجهة عربية/إنجليزية كاملة مع اتجاه RTL/LTR.
- مظهر فاتح ومظهر داكن.
- تكبير/تصغير الواجهة (70% – 200%) وحفظ المستوى.
- ملء الشاشة (F11)، سحب وإفلات الروابط والملفات، اتفاقية ترخيص ثنائية اللغة.

#### التحديثات وGitHub
- التحقق التلقائي من وجود إصدار جديد على GitHub Releases عند التشغيل (قابل للتعطيل).
- قسم «التحديثات والاتصال بـ GitHub» في الإعدادات: تحقق يدوي، تنزيل المثبّت مع عرض التقدم، فتح صفحة الإصدارات، وفتح المستودع.
- إشعار صوتي وقائمة «حول البرنامج» بروابط التواصل والمتابعة.

### التثبيت
1. نزّل `EasyDownload-Setup-2.1.0.exe` من [صفحة الإصدارات](https://github.com/fady-shehata0/Easy-Download/releases).
2. شغّل المثبّت واختر اللغة (العربية/الإنجليزية) ووافق على اتفاقية الترخيص.
3. ينشئ المثبّت اختصاراً على سطح المكتب وفي قائمة ابدأ، ويثبّت `EasyDownload.exe` مع `yt-dlp.exe` و`ffmpeg.exe`.
4. يمكن أيضاً استخدام النسخة المحمولة `EasyDownload-Portable-2.1.0.zip` بدون تثبيت.
5. للتحقق من سلامة الملفات استخدم `SHA256SUMS.txt` المرفق مع الإصدار.

### اختصارات لوحة المفاتيح
| الاختصار | الوظيفة |
|---|---|
| `Ctrl+N` | تنزيل جديد |
| `Ctrl+,` | الإعدادات |
| `Ctrl+D` | إظهار/إخفاء قائمة التنزيلات |
| `Ctrl+P` | إيقاف/استئناف التنزيل الحالي |
| `F9` | قراءة حالة التنزيل الحالية |
| `Ctrl+Plus` / `Ctrl+Minus` / `Ctrl+0` | تكبير / تصغير / إعادة ضبط العرض |
| `Ctrl+MouseWheel` | تكبير/تصغير العرض |
| `F11` | ملء الشاشة |
| `F6` | الانتقال إلى شريط القوائم |
| `F1` | المساعدة |
| `Esc` | الرجوع من الشاشات الفرعية |

### التواصل مع المطور
- **فادي شحاته (Fady Shehata)** — مدرّب ومطور برمجيات ومواقع ومهتم بأدوات المكفوفين.
- فيسبوك: <https://fb.com/fady.shehata.eg>
- تليجرام: <https://t.me/fady_shehata>
- المدونة: <https://eng-fadyshehata.blogspot.com/>
- GitHub: <https://github.com/fady-shehata0>
- يوتيوب: <https://www.youtube.com/@eng-fadyshehata>

---

## English

### Overview
**Easy Download** is a lightweight, professional Windows desktop application for downloading video and audio from **YouTube**, **SoundCloud** and **1000+ sites** through the bundled `yt-dlp` engine, plus full support for direct HTTP/HTTPS links. It is built with **C# 12**, **WPF** and **.NET 8**, and ships as a self-contained single-file executable with a bilingual Inno Setup installer.

### Highlights
- **Formats:** MP4 (best, 1080p, 720p, 480p, 360p), MP3 high quality, M4A, WAV, original audio.
- **Bundled tools:** `yt-dlp.exe` and `ffmpeg.exe` are shipped beside the app — no extra downloads for end users.
- **Reliable downloads:** queue, pause/resume/cancel/retry, HTTP Range resume for direct links, download list side panel.
- **Accessibility-first:** automatic UIA live-region announcements for start, stage changes, pause, resume, completion (with save folder), failure and cancellation — no focus change required. `F9` reads the current status at any time, and every list row exposes a complete spoken summary.
- **Customizable:** Arabic/English UI with RTL/LTR, light/dark themes, zoom 70–200%, F11 fullscreen, drag & drop.
- **GitHub updates:** built-in GitHub Releases update check with automatic startup check (optional), manual check, installer download with progress, and release/repository links.
- **Installer:** bilingual wizard, license page, desktop and Start-menu shortcuts, clean uninstaller.

### Architecture
| Layer | Implementation |
|---|---|
| UI | WPF (XAML), custom `LiveTextBlock` live region, dynamic resource theming |
| Download engine | `yt-dlp.exe` + `ffmpeg.exe` (media sites), `HttpClient` (direct links) |
| Updates | GitHub Releases REST API (`UpdateService`) |
| Persistence | JSON settings/history under `%AppData%\EasyDownload` |
| Packaging | .NET 8 self-contained single-file publish + Inno Setup |

More details: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

### Build from source
Requirements: Windows 10/11 x64, [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), [Inno Setup 6](https://jrsoftware.org/isinfo.php) (for the installer).

```powershell
# Portable build + download/verify helper tools + installer
powershell -ExecutionPolicy Bypass -File .\build-csharp.ps1

# Portable build only (no installer)
powershell -ExecutionPolicy Bypass -File .\build-csharp.ps1 -SkipInstaller

# Run directly from source
dotnet run --project EasyDownload\EasyDownload.csproj
```

### Install with PowerShell / WinGet
After the WinGet Community package is approved and merged:

```powershell
winget install --id FadyShehata.EasyDownload --exact --source winget
```

Or run the repository script:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\install-winget.ps1
```

The script uses the exact WinGet package identifier and accepts the package/source agreements.

Outputs:
- `dist-csharp\EasyDownload.exe` — self-contained portable executable
- `dist-csharp\yt-dlp.exe`, `dist-csharp\ffmpeg.exe`
- `installer-output\EasyDownload-Setup-2.1.0.exe`

### Project structure
```
EasyDownload/                     WPF application (.NET 8)
  App.xaml(.cs)                   Styles, themes and dynamic resources
  MainWindow.xaml(.cs)            Main window, download list, live announcements
  Controls/LiveTextBlock.cs       Reliable UIA live region control
  Models/                         DownloadJob, HistoryEntry
  Services/
    AppInfo.cs                    Version, GitHub and developer links
    DownloadService.cs            yt-dlp and direct HTTP download pipeline
    UpdateService.cs              GitHub update check and installer download
    Localization.cs               Arabic/English strings + license text
    ThemeService.cs               Light/dark theme brushes
    Tools.cs                      Locates yt-dlp and ffmpeg
  Views/                          Settings, Help/About, History windows
build-csharp.ps1                  Publish + helper tools + Inno Setup build
installer.iss                     Inno Setup script
.github/workflows/build.yml      CI build + automatic GitHub Release on tags
scripts/publish-github.ps1        Helper to create repo, push and publish release
docs/                             Architecture, release notes and screenshots
```

### Releases & CI
- Every push to `main` builds the app and installer in GitHub Actions and uploads artifacts.
- Pushing a tag like `v2.1.0` automatically builds and publishes a GitHub Release with the installer, portable ZIP, `LICENSE.txt` and `SHA256SUMS.txt`.
- Release notes are taken from `docs/release-notes-<tag>.md` when present (see [docs/release-notes-v2.1.0.md](docs/release-notes-v2.1.0.md)); otherwise bilingual notes are generated automatically.

```powershell
git tag v2.1.0
git push origin main --tags
```

Or use the helper (requires GitHub CLI and `gh auth login`):
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\publish-github.ps1 -CreateRelease
```

### Usage notes
- The app does not bypass DRM or access restrictions.
- Site support depends on `yt-dlp`; some sites may change and require an updated engine.
- Download only content you have the right to download.

### License
See [LICENSE.txt](LICENSE.txt). Bundled `yt-dlp` (Unlicense) and `FFmpeg` (GPL/LGPL depending on build) remain under their respective licenses.

The code is available for inspection; use is personal and non-commercial under the current license.

### Third-party licenses
- **FFmpeg:** the bundled build is GPL v3 or later (`--enable-gpl --enable-version3`). See [third-party-licenses/FFmpeg-LICENSE.txt](third-party-licenses/FFmpeg-LICENSE.txt).
- **yt-dlp:** Unlicense. See [third-party-licenses/yt-dlp-LICENSE.txt](third-party-licenses/yt-dlp-LICENSE.txt).

---

## 👨‍💻 المطور | Author

**فادي شحاته — Fady Shehata**
Trainer · Software & Web Developer · Accessibility & AI enthusiast

[![Facebook](https://img.shields.io/badge/Facebook-fady.shehata.eg-1877F2?logo=facebook&logoColor=white)](https://fb.com/fady.shehata.eg)
[![Telegram](https://img.shields.io/badge/Telegram-fady_shehata-26A5E4?logo=telegram&logoColor=white)](https://t.me/fady_shehata)
[![GitHub](https://img.shields.io/badge/GitHub-fady--shehata0-181717?logo=github&logoColor=white)](https://github.com/fady-shehata0)
[![Blog](https://img.shields.io/badge/Blog-eng--fadyshehata.blogspot.com-FF5722?logo=blogger&logoColor=white)](https://eng-fadyshehata.blogspot.com/)
[![YouTube](https://img.shields.io/badge/YouTube-Fady%20Shehata%20Tech-FF0000?logo=youtube&logoColor=white)](https://www.youtube.com/@eng-fadyshehata)

<p align="center"><sub>© 2026 فادي شحاته — Fady Shehata. All rights reserved.</sub></p>
