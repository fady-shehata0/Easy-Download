# إيزي داونلود 2.5.0 — أصوات الأحداث وسلامة التنزيل | Easy Download 2.5.0

## العربية

### الجديد في الإصدار 2.5.0 (ويندوز)
- **أصوات أحداث البرنامج:** أصوات تعبيرية عند فتح البرنامج وإغلاقه، اكتشاف الرابط أو نسخه، لصق الرابط، نجاح التحقق من الرابط، بدء التنزيل، إكمال التنزيل، وفشل التنزيل.
- **تخصيص كامل للأصوات:** 14 نغمة مدمجة، تشغيل أو إيقاف كل صوت بشكل مستقل، اختيار النغمة أو ملف WAV مخصص من جهازك، كتم عام، مستوى صوت من 0 إلى 100، وزر لاستعادة الإعدادات الافتراضية.
- **قسم الأصوات في الإعدادات:** واجهة سهلة الاستخدام مع زر **تجربة** لكل حدث ووصف كامل لقارئات الشاشة، مع أمر **عرض ← تفعيل/كتم أصوات الأحداث** من القائمة، وحفظ الإعدادات تلقائياً في `settings.json`.
- **تحسينات سلامة التنزيل:**
  - التحقق من عدد البايتات المستلمة قبل اعتبار التنزيل مكتملاً لرفض التنزيلات المقطوعة.
  - رفض صفحات HTML والملفات غير المطابقة للامتداد المطلوب بدلاً من حفظها كملفات.
  - فشل تنزيلات الوسائط إذا خرج `yt-dlp` دون إنتاج ملف.
  - التحقق من الاستكمال باستخدام `If-Range` وفحص إزاحة `Content-Range` قبل إضافة البيانات.
  - التعامل مع استجابة HTTP 416 كمكتملة فقط عندما يطابق الحجم الإجمالي الملف المحلي.
- **الاختبارات:** إضافة اختبارات لخدمة الأصوات ليصبح الإجمالي **187 اختباراً ناجحاً**.

### الملفات المتوفرة
- `EasyDownload-Setup-2.5.0.exe` — المثبّت (يدعم العربية والإنجليزية ويتضمن `yt-dlp` و`FFmpeg`).
- `EasyDownload-Portable-2.5.0.zip` — النسخة المحمولة (جاهزة للتشغيل دون تثبيت).
- `SHA256SUMS.txt` — بصمات التحقق من سلامة الملفات.
- `LICENSE.txt`، `FFmpeg-LICENSE.txt`، `yt-dlp-LICENSE.txt` — ملفات الترخيص.

---

## English

### What's new in 2.5.0 (Windows)
- **Application event sounds:** Expressive sounds when the app opens or closes, a link is detected/copied, a link is pasted, link verification succeeds, a download starts, a download completes, or a download fails.
- **Full sound customization:** 14 built-in chimes, per-event enable/disable, preset selection or a custom WAV file from your device, master mute, 0–100 volume, and reset to defaults.
- **Sounds section in Settings:** Accessible UI with a **Test** button for each event and complete screen-reader labels, plus a **View → Toggle event sounds** menu command, with settings persisted in `settings.json`.
- **Download integrity improvements:**
  - Verify the received byte count before marking a download complete to reject truncated transfers.
  - Reject HTML pages and mismatched content returned under a file extension instead of saving them as downloads.
  - Fail media downloads when `yt-dlp` exits without producing an output file.
  - Validate resume responses with `If-Range` and `Content-Range` offset checks before appending data.
  - Treat HTTP 416 as complete only when the total size matches the local file.
- **Tests:** Added sound service tests, bringing the suite to **187 passing tests**.

### Assets
- `EasyDownload-Setup-2.5.0.exe` — Bilingual Windows installer bundling `yt-dlp` and `FFmpeg`.
- `EasyDownload-Portable-2.5.0.zip` — Portable Windows package (no installation required).
- `SHA256SUMS.txt` — SHA-256 verification checksums.
- `LICENSE.txt`, `FFmpeg-LICENSE.txt`, `yt-dlp-LICENSE.txt` — License files.
