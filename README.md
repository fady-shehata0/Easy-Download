# إيزي داونلود - التنزيل السهل | Easy Download

برنامج تنزيل وسائط احترافي لنظام Windows بواجهة WPF (C# / .NET 8)، يدعم تنزيل الفيديو والصوت من YouTube وSoundCloud وأكثر من 1000 موقع عبر محرك `yt-dlp` المرفق، إضافة إلى الروابط المباشرة عبر HTTP/HTTPS.

- **المطور:** فادي شحاته (Fady Shehata)
- **الإصدار الحالي:** 2.1.0
- **الترخيص:** [LICENSE.txt](LICENSE.txt)
- **GitHub:** <https://github.com/fady-shehata0/Easy-Download>
- **الإصدارات:** <https://github.com/fady-shehata0/Easy-Download/releases>

## المزايا

### التنزيل والصيغ
- فيديو MP4: أفضل جودة، 1080p، 720p، 480p، 360p.
- صوت: MP3 بجودة عالية، M4A، WAV، والصوت الأصلي بدون تحويل.
- محرك `yt-dlp.exe` وإضافة `ffmpeg.exe` مرفقان مع البرنامج والمثبّت، فلا يحتاج المستخدم إلى تنزيل أي أدوات.
- الروابط المباشرة تُنزَّل عبر HttpClient المدمج مع دعم الاستئناف (HTTP Range).
- إيقاف مؤقت واستئناف وإلغاء وإعادة محاولة، وقائمة انتظار وقائمة تنزيلات جانبية.

### الواجهة والتخصيص
- واجهة عربية/إنجليزية كاملة مع اتجاه RTL/LTR.
- مظهر فاتح ومظهر داكن.
- تكبير/تصغير الواجهة (70% – 200%) مع حفظ المستوى.
- ملء الشاشة (F11)، وأيقونة وخلفية متدرجة وهوية بصرية موحّدة.
- سحب وإفلات الروابط أو ملفات `.url`/`.txt` داخل النافذة.
- إعدادات محفوظة: اللغة، الصيغة الافتراضية، مجلد الحفظ، المظهر، التكبير، التحقق التلقائي من التحديثات.

### إمكانية الوصول (قارئ الشاشة)
- **إعلانات فورية (Live Regions):** حالة التنزيل تُعلن تلقائياً عند البدء، مراحل الدمج/استخراج الصوت، الإيقاف المؤقت، الاستئناف، الاكتمال، الفشل، والإلغاء — دون الحاجة إلى نقل التركيز.
- **قراءة الحالة في أي وقت:** اضغط `F9` أو اختر «التنزيلات ← قراءة حالة التنزيل»، ويُحدَّث اسم عنصر القائمة تلقائياً بحالة التنزيل الحالية.
- **قائمة التنزيلات:** التنقل بين السطور بالسهمين أعلى/أسفل، وكل سطر يحمل اسماً وصولياً كاملاً (الاسم، الصيغة، الحالة، التقدم، الحجم، السرعة).
- **سجل التنزيلات:** قائمة بسطور قابلة للتنقل بالأسهم مع قراءة كاملة لكل سجل.
- **حول البرنامج:** سطور البيانات وروابط التواصل في قوائم يمكن التنقل بينها بالأسهم وفتح الروابط بـ Enter أو النقر المزدوج.
- **شريط القوائم:** الوصول إليه بـ `F6` وخارجه عن ترتيب Tab.
- دعم كامل للوحة المفاتيح: `Esc` لإغلاق الشاشات الفرعية، `Ctrl+,` للإعدادات، `Ctrl+D` للقائمة الجانبية، `Ctrl+P` للإيقاف/الاستئناف، `Ctrl+N` لتنزيل جديد.

### التحديثات والتواصل
- التحقق التلقائي من وجود إصدار جديد على GitHub عند تشغيل البرنامج (يمكن تعطيله من الإعدادات).
- قسم «التحديثات والاتصال بـ GitHub» في الإعدادات: التحقق اليدوي، تنزيل المثبّت الجديد مع عرض التقدم، فتح صفحة الإصدارات، وفتح مستودع البرنامج.
- أمر «التحقق من التحديثات...» في قائمة المساعدة.
- بيانات التواصل مع المطور:
  - فيسبوك: <https://fb.com/fady.shehata.eg>
  - تليجرام: <https://t.me/fady_shehata>
  - المدونة: <https://eng-fadyshehata.blogspot.com/>
  - GitHub: <https://github.com/fady-shehata0>

## التثبيت

1. نزّل ملف `EasyDownload-Setup-2.1.0.exe` من [صفحة الإصدارات](https://github.com/fady-shehata0/Easy-Download/releases).
2. شغّل المثبّت واختر اللغة (العربية/الإنجليزية)، ووافق على اتفاقية الترخيص.
3. ينشئ المثبّت اختصاراً على سطح المكتب وفي قائمة ابدأ، ويثبّت `EasyDownload.exe` مع `yt-dlp.exe` و`ffmpeg.exe`.

## البناء من المصدر

### المتطلبات
- Windows 10/11 (x64)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Inno Setup 6](https://jrsoftware.org/isinfo.php) (لبناء المثبّت)

### الأوامر

```powershell
# بناء نسخة محمولة + تنزيل المحركات + إنشاء المثبّت
powershell -ExecutionPolicy Bypass -File .\build-csharp.ps1

# بناء نسخة محمولة فقط (بدون مثبّت)
powershell -ExecutionPolicy Bypass -File .\build-csharp.ps1 -SkipInstaller

# تشغيل البرنامج مباشرة من المصدر
dotnet run --project EasyDownload\EasyDownload.csproj
```

المخرجات:
- `dist-csharp\EasyDownload.exe` (نسخة محمولة بملف واحد، self-contained)
- `dist-csharp\yt-dlp.exe` و`dist-csharp\ffmpeg.exe`
- `installer-output\EasyDownload-Setup-2.1.0.exe`

> يحمّل سكربت البناء `yt-dlp.exe` ويتحقق من بصمة SHA-256 الخاصة به، ويحمّل `ffmpeg.exe` عند الحاجة.

## بنية المشروع

```
EasyDownload/                 مشروع WPF (.NET 8)
  App.xaml                    أنماط الواجهة والسمات الديناميكية
  MainWindow.xaml(.cs)        الشاشة الرئيسية وقائمة التنزيلات والإعلانات الصوتية
  Controls/LiveTextBlock.cs   منطقة حية موثوقة لقارئ الشاشة (UIA Live Region)
  Models/                     DownloadJob وHistoryEntry
  Services/
    AppInfo.cs                الإصدار والروابط الرسمية
    DownloadService.cs        التنزيل عبر yt-dlp والروابط المباشرة
    UpdateService.cs          التحقق من تحديثات GitHub وتنزيل المثبّت
    Localization.cs           نصوص عربية/إنجليزية + الترخيص
    ThemeService.cs           المظهر الفاتح/الداكن
    Tools.cs                  تحديد مسار yt-dlp و ffmpeg
  Views/                      SettingsWindow وHelpWindow وHistoryWindow
build-csharp.ps1              بناء ونشر وتجميع المثبّت
installer.iss                 سكربت Inno Setup
.github/workflows/build.yml   البناء التلقائي وإصدار GitHub Releases
scripts/publish-github.ps1    مساعد لرفع المستودع والإصدارات
LICENSE.txt                   اتفاقية الترخيص
```

## الإصدارات والنشر على GitHub

- كل دفعة إلى `main` تشغّل البناء والاختبار وتنتج نسخة قابلة للتنزيل كـ Artifact.
- إنشاء وسم (Tag) بالشكل `v2.1.0` يُنشئ تلقائياً GitHub Release ويضمّن المثبّت والنسخة المحمولة.

```powershell
git tag v2.1.0
git push origin main --tags
```

أو باستخدام السكربت المساعد (يتطلب GitHub CLI): `powershell -ExecutionPolicy Bypass -File .\scripts\publish-github.ps1`.

## اختصارات لوحة المفاتيح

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

## حدود الاستخدام

- لا يتجاوز البرنامج حماية DRM أو قيود الوصول.
- يعتمد دعم المواقع على `yt-dlp`؛ بعض المواقع قد تتغير طريقة عملها وتحتاج تحديث المحرك.
- استخدم البرنامج مع المحتوى الذي تملك حق تنزيله فقط.

## التواصل

- **فادي شحاته (Fady Shehata)**
- فيسبوك: <https://fb.com/fady.shehata.eg>
- تليجرام: <https://t.me/fady_shehata>
- المدونة: <https://eng-fadyshehata.blogspot.com/>
- GitHub: <https://github.com/fady-shehata0>
