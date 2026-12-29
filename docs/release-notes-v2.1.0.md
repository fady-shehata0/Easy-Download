# إيزي داونلود 2.1.0 — التنزيل السهل | Easy Download 2.1.0

<div dir="rtl">

## عن هذا الإصدار

**إيزي داونلود — التنزيل السهل** برنامج احترافي لتنزيل الفيديو والصوت على Windows، مبني بـ **C# 12** و **WPF** و **.NET 8**، ويعمل بمحرك `yt-dlp` المرفق مع `FFmpeg` لدعم **YouTube** و **SoundCloud** وأكثر من **1000 موقع**، إضافةً إلى الروابط المباشرة عبر HTTP/HTTPS.

هذا الإصدار **2.1.0** يركّز على **إمكانية الوصول لقارئ الشاشة**، والتحديثات عبر GitHub، وإعادة تسمية المشروع بالكامل إلى **Easy Download** استعداداً للنشر الاحترافي.

## أبرز المزايا

### إمكانية الوصول (قارئ الشاشة)
- **إعلانات تلقائية فورية** عبر UIA Live Regions عند بدء التنزيل، تغيّر المرحلة، الإيقاف المؤقت، الاستئناف، الاكتمال (مع مجلد الحفظ)، الفشل، والإلغاء — دون الحاجة إلى نقل التركيز.
- **F9** أو **التنزيلات ← قراءة حالة التنزيل** لسماع الحالة الحالية في أي وقت.
- **قائمة التنزيلات** و **سجل التنزيلات** و **بيانات «حول البرنامج»** قوائم قابلة للتنقل بالأسهم، مع ملخص وصولي كامل لكل سطر (الاسم، الصيغة، الحالة، التقدم، الحجم، السرعة).
- نقل التركيز تلقائياً إلى أزرار التنزيل عند بدء التنزيل، وتقليل تحديثات التقدم عالية التردد.

### التنزيل والصيغ
- فيديو MP4: أفضل جودة، 1080p، 720p، 480p، 360p.
- صوت: MP3 بجودة عالية، M4A، WAV، والصوت الأصلي.
- قائمة انتظار، إيقاف مؤقت/استئناف/إلغاء/إعادة محاولة، وقائمة تنزيلات جانبية.
- دعم الروابط المباشرة عبر `HttpClient` مع استئناف HTTP Range.
- `yt-dlp 2026.12.12` و `FFmpeg` مرفقان مع البرنامج والمثبّت.

### الواجهة والتخصيص
- واجهة عربية/إنجليزية كاملة مع اتجاه RTL/LTR.
- مظهر فاتح ومظهر داكن.
- تكبير العرض 70% – 200% (Ctrl + Plus/Minus/0 أو Ctrl + عجلة الفأرة).
- ملء الشاشة (F11)، سحب وإفلات الروابط، اتفاقية ترخيص ثنائية اللغة.
- اختصارات لوحة مفاتيح شاملة مع قوائم يمكن الوصول إليها عبر F6.

### التحديثات وGitHub
- التحقق التلقائي من وجود إصدار جديد على GitHub Releases عند التشغيل (قابل للتعطيل).
- قسم **التحديثات والاتصال بـ GitHub** في الإعدادات: تحقق يدوي، تنزيل المثبّت مع عرض التقدم وإمكانية الإلغاء، فتح صفحة الإصدارات، وفتح المستودع.
- إعلان صوتي لنتيجة التحقق من التحديث.

### التثبيت
- مثبّت Inno Setup ثنائي اللغة (العربية/الإنجليزية) مع صفحة ترخيص، واختصار على سطح المكتب، واختصار في قائمة ابدأ، وأداة إلغاء تثبيت نظيفة.
- نسخة محمولة (Portable) لا تحتاج إلى تثبيت.

## المحتويات المرفقة

| الملف | الوصف |
|---|---|
| `EasyDownload-Setup-2.1.0.exe` | المثبّت الكامل لنظام Windows 10/11 x64 (يتضمن `EasyDownload.exe` و `yt-dlp.exe` و `FFmpeg`) |
| `EasyDownload-Portable-2.1.0.zip` | النسخة المحمولة: فك الضغط ثم شغّل `EasyDownload.exe` |
| `SHA256SUMS.txt` | بصمات SHA-256 للملفات للتحقق من السلامة |
| `LICENSE.txt` | اتفاقية الترخيص |

## ملاحظات
- يتطلب نظام **Windows 10/11 (64-bit)**.
- البرنامج لا يتجاوز حماية DRM أو القيود التقنية، وأنت مسؤول عن التأكد من حقك في تنزيل المحتوى.
- دعم المواقع يعتمد على `yt-dlp` وقد تتغير بعض المواقع وتحتاج إلى تحديث المحرك.
- تم اختبار الإصدار على Windows 11 بدقة عرض 150% مع تنزيلات روابط مباشرة، والتنقل بالأسهم، والإعلانات الصوتية، والترحيل من الإعدادات القديمة.

</div>

---

## About this release

**Easy Download** is a professional Windows media downloader built with **C# 12**, **WPF** and **.NET 8**. It uses the bundled `yt-dlp` engine and `FFmpeg` to support **YouTube**, **SoundCloud** and **1000+ sites**, plus direct HTTP/HTTPS links.

Version **2.1.0** focuses on **screen-reader accessibility**, built-in GitHub update checking, and the complete rename to **Easy Download**.

### Highlights
- **Accessibility first:** automatic UIA live-region announcements for start, stage changes, pause, resume, completion (with save folder), failure and cancellation — no focus change required. `F9` reads the current status, and the download list, history and About/contact lists are arrow-navigable with full spoken summaries.
- **Formats:** MP4 (best, 1080p, 720p, 480p, 360p), MP3 high quality, M4A, WAV, original audio.
- **Download manager:** queue, pause/resume/cancel/retry, HTTP Range resume for direct links, and a side download list.
- **Customizable UI:** Arabic/English with RTL/LTR, light/dark themes, zoom 70–200%, F11 fullscreen, drag & drop.
- **GitHub updates:** optional automatic startup check, manual check in Settings, installer download with progress and cancel, plus release and repository links.
- **Installer:** bilingual Inno Setup wizard with license page, desktop shortcut, Start-menu shortcut and clean uninstaller.

### Assets
- `EasyDownload-Setup-2.1.0.exe` — full installer for Windows 10/11 x64 (includes `EasyDownload.exe`, `yt-dlp.exe` and `FFmpeg`).
- `EasyDownload-Portable-2.1.0.zip` — portable build; extract and run `EasyDownload.exe`.
- `SHA256SUMS.txt` — SHA-256 checksums for verifying downloads.
- `LICENSE.txt` — license agreement.

### Requirements & notes
- Windows 10/11 x64.
- This app does not bypass DRM or access restrictions. Download only content you have the right to download.
- Site support depends on `yt-dlp`; some sites may change and require an updated engine.

---

## 👨‍💻 المطور | Author

**فادي شحاته — Fady Shehata**
Trainer · Software & Web Developer · Accessibility & AI enthusiast

- Facebook: <https://fb.com/fady.shehata.eg>
- Telegram: <https://t.me/fady_shehata>
- GitHub: <https://github.com/fady-shehata0>
- Blog: <https://eng-fadyshehata.blogspot.com/>
- YouTube: <https://www.youtube.com/@eng-fadyshehata>
