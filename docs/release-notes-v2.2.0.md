# إيزي داونلود 2.2.0 — التنزيل السهل | Easy Download 2.2.0

<div dir="rtl">

## عن هذا الإصدار

الإصدار 2.2.0 هو تحديث كبير في الإتاحة والثبات والخصوصية وتجربة التحديث، ومصمم ليكون أكثر راحة لمستخدمي قارئات الشاشة والاتصال غير المستقر.

### أبرز التحسينات

- حفظ طابور التنزيل واستعادة التنزيلات غير المنتهية بعد إعادة تشغيل البرنامج.
- إعلانات تقدم غير مقاطعة يمكن ضبطها كل 10% أو 25% أو عند الاكتمال فقط.
- إصلاح اختيار فيديوهات قائمة التشغيل بحيث يبقى التحديد ثابتاً أثناء التنقل بالأسهم.
- إضافة Ctrl+A وCtrl+Shift+A لقوائم التشغيل، وEnter لفتح الملفات، وCtrl+Delete لإزالة العناصر المنتهية.
- مدة وحجم تقديري أدق لقوائم التشغيل، مع توضيح الحالات غير المتاحة.
- دعم كوكيز Microsoft Edge وGoogle Chrome وMozilla Firefox محلياً للمحتوى الذي يحتاج تسجيل دخول.
- رسائل أدق لحالات فحص روبوت يوتيوب، SSL، المحتوى المنتهي، والصلاحيات.
- مهلة 15 ثانية لفحص الروابط، وإعادة محاولات ذكية، وتسريع yt-dlp.
- كاش فحص التحديثات، دعم ETag، ورسائل واضحة عند بلوغ حد GitHub.
- تحديث المثبّت بعد تأكيد منفصل لاحق للتحقق من SHA-256، مع حفظ الحالة وإغلاق نظيف.
- حماية أكبر للخصوصية: سجل الحافظة يحفظ بصمات مختصرة فقط وبحد أقصى 50 عنصراً.
- دعم Windows High Contrast وتحديث المظهر أثناء تشغيل البرنامج.
- نافذة الخطأ الآن تفتح مجلد السجلات وتنسخ معلومات النظام، مع تقليم السجلات القديمة.

### الاختبارات

- 90 اختباراً ناجحاً.
- البناء يمر بلا تحذيرات nullable.
- التنسيق ومفاتيح الترجمة وبوابات الإصدار تمر تلقائياً.
- يحتاج الإصدار إلى جلسة يدوية نهائية بـ NVDA قبل اعتباره متحققاً تماماً في الإتاحة.

</div>

---

## About this release

Easy Download 2.2.0 is a major accessibility, reliability, privacy, and update-flow release.

### Highlights

- Persistent and restorable download queue.
- Polite, configurable progress announcements.
- Stable playlist multi-selection and complete keyboard workflows.
- Better playlist durations and estimates.
- Local browser-cookie support for Edge, Chrome and Firefox.
- Clearer yt-dlp, SSL, permissions, update, and GitHub rate-limit messages.
- Smarter retries, 15-second probe timeout, and faster yt-dlp fragments.
- ETag update caching and a safer post-checksum installer confirmation.
- Hashed, capped clipboard history.
- Live Windows High Contrast support.
- Better exception diagnostics and 14-day log retention.

## Assets

- `EasyDownload-Setup-2.2.0.exe`
- `EasyDownload-Portable-2.2.0.zip`
- `SHA256SUMS.txt`
- `LICENSE.txt`

## Requirements and note

Windows 10/11 x64. This build is not Authenticode-signed, so Windows may show a SmartScreen warning. Verify the included SHA-256 checksum before running the installer.

Download content only when you have permission or the legal right to do so.
