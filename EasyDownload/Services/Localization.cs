using System.ComponentModel;

namespace EasyDownload.Services;

public enum AppLanguage { Arabic, English }

public sealed class AppLocalization : INotifyPropertyChanged
{
    private static readonly AppLocalization _instance = new();
    public static AppLocalization Instance => _instance;

    private AppLanguage _language = AppLanguage.Arabic;
    public AppLanguage Language
    {
        get => _language;
        set
        {
            if (_language == value) return;
            _language = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        }
    }

    public bool IsArabic => Language == AppLanguage.Arabic;
    public bool IsEnglish => Language == AppLanguage.English;
    public event PropertyChangedEventHandler? PropertyChanged;
    public void Toggle() { Language = IsArabic ? AppLanguage.English : AppLanguage.Arabic; }

    public string this[string key] => key switch
    {
        "AppTitle" => IsArabic ? "إيزي داونلود - التنزيل السهل" : "Easy Download - Simple Downloading",
        "AppShortName" => IsArabic ? "إيزي داونلود" : "Easy Download",
        "Version" => AppInfo.Version,
        "DeveloperName" => IsArabic ? AppInfo.DeveloperNameAr : AppInfo.DeveloperNameEn,
        "DeveloperFull" => "فادي شحاته (Fady Shehata)",
        "BlogUrl" => AppInfo.BlogUrl,
        "HeaderTagline" => IsArabic ? "برنامج تنزيل وسائط متعدد الصيغ — فيديو وصوت" : "Multi-format media downloader — video & audio",
        "VersionBadge" => IsArabic ? "الإصدار {0}" : "Version {0}",
        "ShortcutHint" => IsArabic ? "F1 مساعدة  ·  F6 القائمة  ·  F9 حالة التنزيل  ·  Ctrl+D القائمة الجانبية" : "F1 Help  ·  F6 Menu  ·  F9 Download status  ·  Ctrl+D Side list",
        "ArrowHint" => IsArabic ? "استخدم السهمين أعلى وأسفل للتنقل بين السطور، واضغط Enter أو انقر نقراً مزدوجاً لفتح الرابط." : "Use Up/Down arrows to move between rows; press Enter or double-click to open a link.",
        "ListArrowHint" => IsArabic ? "استخدم السهمين أعلى وأسفل للتنقل بين التنزيلات وقراءة حالتها." : "Use Up/Down arrows to move between downloads and hear their status.",
        "HistoryArrowHint" => IsArabic ? "استخدم السهمين أعلى وأسفل للتنقل بين التنزيلات المحفوظة وقراءة تفاصيلها." : "Use Up/Down arrows to move between saved downloads and read their details.",
        "LinkFacebook" => IsArabic ? "فيسبوك" : "Facebook",
        "LinkTelegram" => IsArabic ? "تليجرام" : "Telegram",
        "LinkFacebookContact" => IsArabic ? "فيسبوك المطور (تواصل)" : "Developer Facebook (contact)",
        "LinkTelegramContact" => IsArabic ? "تليجرام المطور (تواصل)" : "Developer Telegram (contact)",
        "LinkGithubRepo" => IsArabic ? "مستودع البرنامج على GitHub" : "Project repository on GitHub",
        "LinkGithubProfile" => IsArabic ? "حساب المطور على GitHub" : "Developer GitHub profile",
        "LinkX" => "X (Twitter)",
        "LinkFiverr" => "Fiverr",
        "LinkAcademy" => IsArabic ? "أكاديمية الرواد" : "Al-Rowad Academy",
        "LinkBlog" => IsArabic ? "مدونة فادي شحاته" : "Fady Shehata Blog",

        // Menus
        "MenuFile" => IsArabic ? "_ملف" : "_File",
        "MenuNewDownload" => IsArabic ? "تنزيل جديد" : "New download",
        "MenuSettings" => IsArabic ? "الإعدادات..." : "Settings...",
        "MenuExit" => IsArabic ? "خروج" : "Exit",
        "MenuDownloads" => IsArabic ? "_التنزيلات" : "_Downloads",
        "MenuStatus" => IsArabic ? "قراءة حالة التنزيل" : "Read download status",
        "MenuDownloadList" => IsArabic ? "قائمة التنزيلات" : "Download list",
        "MenuHistory" => IsArabic ? "سجل التنزيلات" : "Download history",
        "MenuView" => IsArabic ? "_عرض" : "_View",
        "MenuZoomIn" => IsArabic ? "تكبير العرض" : "Zoom in",
        "MenuZoomOut" => IsArabic ? "تصغير العرض" : "Zoom out",
        "MenuZoomReset" => IsArabic ? "الحجم الطبيعي" : "Reset zoom",
        "MenuTheme" => IsArabic ? "تبديل المظهر (فاتح/داكن)" : "Toggle theme (light/dark)",
        "MenuFullscreen" => IsArabic ? "ملء الشاشة" : "Full screen",
        "MenuHelp" => IsArabic ? "م_ساعدة" : "_Help",
        "MenuHowTo" => IsArabic ? "طريقة الاستخدام" : "How to use",
        "MenuAbout" => IsArabic ? "حول البرنامج" : "About",
        "MenuLicense" => IsArabic ? "اتفاقية الترخيص" : "License agreement",
        "MenuCheckUpdates" => IsArabic ? "التحقق من التحديثات..." : "Check for updates...",
        "MenuGithub" => IsArabic ? "مستودع البرنامج على GitHub" : "Project repository on GitHub",
        "MenuContact" => IsArabic ? "التواصل مع المطور" : "Contact the developer",

        // Home
        "HomeTitle" => IsArabic ? "تنزيل جديد" : "New download",
        "HomeSubtitle" => IsArabic ? "الصق رابط الوسائط أو الملف ثم اختر الصيغة واضغط (بدء التنزيل). يدعم الروابط المباشرة و YouTube و SoundCloud وأكثر من 1000 موقع." : "Paste a media or file link, choose a format, then press (Start download). Supports direct links, YouTube, SoundCloud and 1000+ sites.",
        "UrlLabel" => IsArabic ? "الرابط (HTTP/HTTPS):" : "Link (HTTP/HTTPS):",
        "UrlPlaceholder" => IsArabic ? "مثال: https://www.youtube.com/watch?v=..." : "e.g. https://www.youtube.com/watch?v=...",
        "DropHint" => IsArabic ? "يمكنك أيضاً سحب وإفلات الرابط هنا." : "You can also drag and drop a link here.",
        "DropOverlay" => IsArabic ? "أفلت الرابط هنا لإضافته" : "Drop the link here to add it",
        "LinkDropped" => IsArabic ? "تم إدراج الرابط بالسحب والإفلات. اضغط (بدء التنزيل)." : "Link inserted by drag and drop. Press (Start download).",
        "FormatLabel" => IsArabic ? "الصيغة:" : "Format:",
        "FormatNote" => IsArabic ? "تُطبَّق الصيغة على مواقع الوسائط (YouTube، SoundCloud...)؛ الروابط المباشرة تُنزَّل كما هي." : "Format applies to media sites (YouTube, SoundCloud...); direct links are downloaded as-is.",
        "FormatBest" => IsArabic ? "أفضل جودة (فيديو MP4)" : "Best quality (MP4 video)",
        "Format1080" => IsArabic ? "فيديو MP4 - 1080p" : "Video MP4 - 1080p",
        "Format720" => IsArabic ? "فيديو MP4 - 720p" : "Video MP4 - 720p",
        "Format480" => IsArabic ? "فيديو MP4 - 480p" : "Video MP4 - 480p",
        "Format360" => IsArabic ? "فيديو MP4 - 360p" : "Video MP4 - 360p",
        "FormatMp3" => IsArabic ? "صوت MP3 (جودة عالية)" : "Audio MP3 (high quality)",
        "FormatM4a" => IsArabic ? "صوت M4A" : "Audio M4A",
        "FormatWav" => IsArabic ? "صوت WAV" : "Audio WAV",
        "FormatAudioOriginal" => IsArabic ? "الصوت الأصلي (بدون تحويل)" : "Original audio (no conversion)",
        "AddToList" => IsArabic ? "إضافة إلى قائمة التنزيل" : "Add to download list",
        "StartDownload" => IsArabic ? "بدء التنزيل" : "Start download",
        "ShowList" => IsArabic ? "قائمة التنزيلات" : "Download list",
        "HideList" => IsArabic ? "إخفاء القائمة" : "Hide list",
        "ListHeader" => IsArabic ? "قائمة التنزيلات" : "Download list",
        "CloseList" => IsArabic ? "إغلاق القائمة" : "Close list",

        // Download screen
        "StatusLabel" => IsArabic ? "الحالة:" : "Status:",
        "ProgressLabel" => IsArabic ? "التقدم:" : "Progress:",
        "DownloadedLabel" => IsArabic ? "تم التنزيل:" : "Downloaded:",
        "RemainingLabel" => IsArabic ? "المتبقي:" : "Remaining:",
        "SpeedLabel" => IsArabic ? "السرعة:" : "Speed:",
        "PauseDownload" => IsArabic ? "إيقاف مؤقت" : "Pause",
        "ResumeDownload" => IsArabic ? "استئناف" : "Resume",
        "CancelDownload" => IsArabic ? "إلغاء" : "Cancel",
        "BackToHome" => IsArabic ? "تنزيل جديد" : "New download",
        "OpenFolder" => IsArabic ? "فتح مجلد الحفظ" : "Open save folder",
        "Retry" => IsArabic ? "إعادة المحاولة" : "Retry",
        "NoDownloadTitle" => IsArabic ? "لا يوجد تنزيل محدد" : "No download selected",
        "NoDownloadText" => IsArabic ? "ابدأ تنزيلاً جديداً أو اختر عنصراً من قائمة التنزيلات." : "Start a new download or choose an item from the download list.",
        "FormatRequiredFfmpeg" => IsArabic ? "هذه الصيغة تتطلب FFmpeg، وهو غير موجود بجوار البرنامج." : "This format requires FFmpeg, which is not available beside the app.",
        "ExtractAudioPending" => IsArabic ? "جاري استخراج الصوت..." : "Extracting audio...",
        "ErrorVideoDeleted" => IsArabic ? "الفيديو لم يعد متاحاً. ربما حُذف الفيديو أو أُزيل من الموقع. افتح الرابط في المتصفح للتأكد، ثم جرّب رابطاً آخر أو رابطاً بديلاً." : "The video is no longer available. It may have been deleted or removed from the site. Open the link in a browser to confirm, then try another link or a replacement.",
        "ErrorPrivate" => IsArabic ? "الفيديو خاص ولا يمكن تنزيله. ربما أنشأه صاحب الحساب وقصر عرضه على أشخاص محددين. اطلب إذناً أو استخدم رابطاً عاماً متاحاً للجميع." : "The video is private and cannot be downloaded. Its owner may have limited it to selected people. Ask for access or use a public link.",
        "ErrorGeoBlocked" => IsArabic ? "الفيديو محظور في بلدك أو منطقتك. ربما قيّدت خدمة الموقع عرضه جغرافياً. جرّب رابطاً آخر، أو استخدم شبكة مسموحة قانونياً إذا كان ذلك مناسباً." : "The video is blocked in your country or region. The service may restrict viewing by location. Try another link, or use a legally permitted network if appropriate.",
        "ErrorLoginRequired" => IsArabic ? "الموقع يحتاج تسجيل دخول للوصول إلى الفيديو. ربما يتطلب المحتوى حساباً أو اشتراكاً. سجّل الدخول في المتصفح أو استخدم رابطاً عاماً لا يحتاج حساباً." : "The site requires sign-in to access the video. The content may require an account or subscription. Sign in in your browser or use a public link that does not require an account.",
        "ErrorBadUrl" => IsArabic ? "الرابط غير صالح أو غير قابل للوصول. ربما كتبت الرابط بصورة ناقصة أو أن الصفحة لم تعد موجودة. انسخ الرابط كاملاً من المتصفح وتأكد أنه يبدأ بـ HTTP أو HTTPS." : "The URL is invalid or unreachable. It may be incomplete, or the page may no longer exist. Copy the full URL from your browser and make sure it starts with HTTP or HTTPS.",
        "ErrorNetwork" => IsArabic ? "تعذر الاتصال بالخدمة أو انقطع الاتصال أثناء التنزيل. ربما الإنترنت أو خادم الموقع غير مستقر. تحقق من الاتصال، وأعد المحاولة لاحقاً." : "The service could not be reached, or the connection dropped during download. The internet or the site server may be unstable. Check your connection and retry later.",
        "ErrorDiskFull" => IsArabic ? "لا توجد مساحة كافية لحفظ الملف. ربما امتلأ القرص أو مجلد الحفظ صغير جداً. حرّر مساحة على القرص أو اختر مجلد حفظ آخر، ثم أعد المحاولة." : "There is not enough space to save the file. The disk or save folder may be full. Free some disk space or choose another save folder, then retry.",
        "ErrorFfmpegMissing" => IsArabic ? "FFmpeg غير موجود، وهو مطلوب لدمج الفيديو والصوت أو تحويل الصيغ. ربما لم تُنزل الأداة بجوار البرنامج. ضع ffmpeg.exe بجوار البرنامج أو أعد تثبيت حزمة البرنامج، ثم أعد المحاولة." : "FFmpeg is missing, but it is required to merge video/audio or convert formats. The tool may not be installed beside the app. Place ffmpeg.exe beside the app or reinstall the app package, then retry.",
        "ErrorFormatUnavailable" => IsArabic ? "الصيغة المطلوبة غير متاحة لهذا الفيديو. ربما حذف الموقع هذه الجودة أو أن تنسيقها غير مدعوم. اختر صيغة أخرى أو استخدم أفضل جودة متاحة." : "The requested format is unavailable for this video. The site may have removed that quality or its format may not be supported. Choose another format or use the best available quality.",
        "ErrorGeneric" => IsArabic ? "تعذر إكمال التنزيل. ربما حدث خطأ في الرابط أو الاتصال أو المحرك. تحقق من الرابط والاتصال، ثم أعد المحاولة؛ ويمكنك فتح تفاصيل فنية للمساعدة." : "The download could not be completed. The link, connection, or download engine may have failed. Check the link and connection, retry, and open Technical Details if you need more help.",
        "TechnicalDetails" => IsArabic ? "تفاصيل فنية" : "Technical Details",
        "TechnicalDetailsTitle" => IsArabic ? "التفاصيل الفنية الأصلية" : "Original Technical Details",
        "Copy" => IsArabic ? "نسخ" : "Copy",

        // Settings
        "SettingsTitle" => IsArabic ? "الإعدادات" : "Settings",
        "SettingsIntro" => IsArabic ? "اضبط سلوك البرنامج ومجلد الحفظ واللغة والتحديثات. اضغط Esc للرجوع." : "Configure the app behavior, save folder, language and updates. Press Esc to go back.",
        "SectionGeneral" => IsArabic ? "عام" : "General",
        "SectionFiles" => IsArabic ? "الملفات والحفظ" : "Files and saving",
        "SectionUpdates" => IsArabic ? "التحديثات والاتصال بـ GitHub" : "Updates and GitHub",
        "SectionComponents" => IsArabic ? "المكونات المساعدة" : "Components",
        "SectionEngine" => IsArabic ? "محرك التنزيل" : "Download Engine",
        "EngineCurrentVersion" => IsArabic ? "الإصدار الحالي:" : "Current version:",
        "EngineLastUpdate" => IsArabic ? "آخر تحديث:" : "Last update:",
        "EngineUpdate" => IsArabic ? "تحديث المحرك" : "Update Engine",
        "EngineRestore" => IsArabic ? "استعادة الإصدار السابق" : "Restore Previous Version",
        "EngineIdle" => IsArabic ? "لم يتم تحديث محرك التنزيل بعد." : "The download engine has not been updated yet.",
        "EngineChecking" => IsArabic ? "جاري التحقق من أحدث إصدار للمحرك..." : "Checking for the latest engine release...",
        "EngineDownloading" => IsArabic ? "جاري تنزيل محرك التنزيل..." : "Downloading the download engine...",
        "EngineDownloadingPercent" => IsArabic ? "جاري تنزيل محرك التنزيل... {0}%" : "Downloading the download engine... {0}%",
        "EngineWaiting" => IsArabic ? "بانتظار انتهاء التنزيلات النشطة قبل استبدال المحرك..." : "Waiting for active downloads to finish before replacing the engine...",
        "EngineUpdated" => IsArabic ? "تم تحديث محرك التنزيل إلى الإصدار {0}." : "The download engine was updated to version {0}.",
        "EngineHashMismatch" => IsArabic ? "فشل التحقق من SHA256 لمحرك التنزيل. المتوقع: {0}، الفعلي: {1}. تم حذف الملف الجديد ولم تمس المحرك الحالي." : "The download engine SHA-256 verification failed. Expected: {0}, actual: {1}. The new file was deleted and the active engine was untouched.",
        "EngineChecksumMissing" => IsArabic ? "ملف SHA2-256SUMS غير متاح أو لا يحتوي على هاش yt-dlp.exe. لم يتم استبدال المحرك." : "SHA2-256SUMS is unavailable or does not contain the yt-dlp.exe hash. The engine was not replaced.",
        "EngineUpdateFailed" => IsArabic ? "تعذر تحديث محرك التنزيل. لم يتم استبدال المحرك." : "Could not update the download engine. The engine was not replaced.",
        "EngineCanceled" => IsArabic ? "تم إلغاء تحديث المحرك." : "Engine update canceled.",
        "EngineRestoring" => IsArabic ? "جاري استعادة الإصدار السابق..." : "Restoring the previous version...",
        "EngineRestored" => IsArabic ? "تمت استعادة الإصدار السابق للمحرك." : "The previous engine version was restored.",
        "EngineRestoreFailed" => IsArabic ? "تعذر استعادة الإصدار السابق. لم يتم تغيير المحرك." : "Could not restore the previous version. The engine was unchanged.",
        "EngineCheckingVersion" => IsArabic ? "جاري قراءة الإصدار..." : "Reading version...",
        "EngineNever" => IsArabic ? "لم يحدث بعد" : "Never",
        "SettingsLanguage" => IsArabic ? "اللغة:" : "Language:",
        "LangArabic" => "العربية",
        "LangEnglish" => "English",
        "SettingsFolder" => IsArabic ? "مجلد الحفظ الافتراضي:" : "Default save folder:",
        "Browse" => IsArabic ? "استعراض..." : "Browse...",
        "SettingsAutoStart" => IsArabic ? "بدء التنزيل تلقائياً عند الإضافة" : "Start download automatically when added",
        "SettingsKeepHistory" => IsArabic ? "حفظ سجل التنزيلات" : "Keep download history",
        "SettingsCheckUpdates" => IsArabic ? "التحقق تلقائياً من التحديثات عند تشغيل البرنامج" : "Check for updates automatically when the app starts",
        "CheckNow" => IsArabic ? "التحقق من التحديثات الآن" : "Check for updates now",
        "UpdateIdle" => IsArabic ? "لم يتم التحقق من التحديثات بعد." : "Not checked for updates yet.",
        "CheckingUpdates" => IsArabic ? "جاري التحقق من التحديثات..." : "Checking for updates...",
        "UpdateUpToDate" => IsArabic ? "أنت تستخدم أحدث إصدار ({0})." : "You are using the latest version ({0}).",
        "UpdateAvailable" => IsArabic ? "يتوفر إصدار جديد: {0} (الحالي: {1})." : "A new version is available: {0} (current: {1}).",
        "UpdateAvailableStatus" => IsArabic ? "يتوفر إصدار جديد {0}. افتح (ملف > الإعدادات > التحديثات) للتحديث." : "A new version {0} is available. Open (File > Settings > Updates) to update.",
        "UpdateCheckFailed" => IsArabic ? "تعذر التحقق من التحديثات: {0}" : "Could not check for updates: {0}",
        "UpdateNoRelease" => IsArabic ? "لم يُنشر أي إصدار على GitHub بعد." : "No release has been published on GitHub yet.",
        "DownloadUpdate" => IsArabic ? "تنزيل التحديث" : "Download update",
        "DownloadingUpdate" => IsArabic ? "جاري تنزيل التحديث... {0}%" : "Downloading update... {0}%",
        "DownloadingUpdateIndeterminate" => IsArabic ? "جاري تنزيل التحديث..." : "Downloading update...",
        "UpdateDownloaded" => IsArabic ? "تم تنزيل التحديث: {0}" : "Update downloaded: {0}",
        "UpdateDownloadedPrompt" => IsArabic ? "تم تنزيل التحديث بنجاح:\n{0}\n\nهل تريد تشغيل المثبّت الآن؟" : "The update was downloaded successfully:\n{0}\n\nRun the installer now?",
        "UpdateDownloadFailed" => IsArabic ? "تعذر تنزيل التحديث: {0}" : "Could not download the update: {0}",
        "UpdateChecksumMissing" => IsArabic ? "ملف SHA256SUMS.txt غير متاح للإصدار المطلوب. لم يتم تشغيل المثبّت." : "SHA256SUMS.txt is not available for this release. The installer was not run.",
        "UpdateHashMismatch" => IsArabic ? "فشل التحقق من SHA256 للمثبّت: {0}. تم حذف الملف ولم يتم تشغيله." : "SHA-256 verification failed for the installer: {0}. The file was deleted and was not run.",
        "UpdateHashLabel" => IsArabic ? "SHA256 للمثبّت المنزّل:" : "Downloaded installer SHA-256:",
        "UpdateSha256" => IsArabic ? "SHA256: {0}" : "SHA-256: {0}",
        "UpdateUnsignedWarning" => IsArabic ? "الملف غير موقّع رقميًا، وقد يظهر تحذير SmartScreen من ويندوز. راجع الملف والهاش قبل التشغيل." : "The file is not digitally signed, and Windows may show a SmartScreen warning. Review the file and hash before running it.",
        "OpenReleases" => IsArabic ? "صفحة الإصدارات على GitHub" : "Releases page on GitHub",
        "OpenRepo" => IsArabic ? "فتح المستودع على GitHub" : "Open repository on GitHub",
        "OpenInBrowser" => IsArabic ? "فتح في المتصفح" : "Open in browser",
        "CheckUpdatesTitle" => IsArabic ? "التحديثات" : "Updates",
        "UpdateFoundTitle" => IsArabic ? "يتوفر تحديث" : "Update available",
        "UpToDateTitle" => IsArabic ? "لا يوجد تحديث" : "Up to date",
        "UpdateFoundPrompt" => IsArabic ? "يتوفر إصدار جديد {0} (الإصدار الحالي {1}).\n\n{2}\nهل تريد فتح صفحة الإصدار على GitHub لتنزيله؟" : "A new version {0} is available (current version {1}).\n\n{2}\nOpen the GitHub release page to download it?",
        "OpenReleaseError" => IsArabic ? "تعذر فتح الرابط في المتصفح." : "Could not open the link in the browser.",
        "GitHubRepoLabel" => IsArabic ? "المستودع:" : "Repository:",
        "ComponentsFFmpeg" => "FFmpeg",
        "ComponentsYtDlp" => "yt-dlp",
        "Available" => IsArabic ? "متوفر" : "Available",
        "Missing" => IsArabic ? "غير موجود" : "Missing",
        "Save" => IsArabic ? "حفظ" : "Save",
        "Cancel" => IsArabic ? "إلغاء" : "Cancel",
        "SettingsSaved" => IsArabic ? "تم حفظ الإعدادات." : "Settings saved.",

        // Help / About
        "HowToTitle" => IsArabic ? "طريقة الاستخدام" : "How to use",
        "AboutTitle" => IsArabic ? "حول البرنامج" : "About",
        "LicenseTitle" => IsArabic ? "اتفاقية الترخيص" : "License agreement",
        "HelpBody" => IsArabic
            ? "1) من الشاشة الرئيسية الصق رابط الوسائط أو الملف، أو اسحب الرابط وأفلته داخل النافذة.\n2) اختر الصيغة المناسبة من قائمة (الصيغة): فيديو MP4 (أفضل جودة أو 1080p/720p/480p/360p) أو صوت MP3 / M4A / WAV / الصوت الأصلي.\n3) سيتحول الزر إلى (بدء التنزيل)؛ اضغط عليه أو اضغط Enter.\n4) ستظهر شاشة التنزيل فيها نسبة التقدم والحجم المنزّل والمتبقي والسرعة.\n5) يعلن قارئ الشاشة حالة التنزيل تلقائياً عند البدء والمراحل والإيقاف المؤقت والاستئناف والاكتمال والفشل. ولسماع الحالة في أي وقت اضغط F9 أو اختر (التنزيلات > قراءة حالة التنزيل).\n6) قائمة التنزيلات تظهر في جانب النافذة بعد بدء أول تنزيل. تنقّل بين سطورها بالسهمين أعلى وأسفل، وسيقرأ قارئ الشاشة اسم كل تنزيل وحالته وتقدمه. يمكن فتحها أو إخفاؤها بزرها أو Ctrl+D.\n7) استخدم أزرار الإيقاف المؤقت والاستئناف والإلغاء في شاشة التنزيل.\n8) لضبط اللغة ومجلد الحفظ والتحديثات استخدم (ملف > الإعدادات) أو Ctrl+,\n9) من قسم (التحديثات) في الإعدادات يمكنك تشغيل التحقق التلقائي من التحديثات، والتحقق يدوياً، وتنزيل التحديث من GitHub، وفتح مستودع البرنامج على GitHub.\n10) يتحقق البرنامج من وجود إصدار جديد على GitHub عند التشغيل تلقائياً (يمكن إيقاف ذلك من الإعدادات).\n11) من قائمة (عرض) يمكنك تكبير/تصغير الواجهة (Ctrl+ + / - / 0)، تبديل المظهر الفاتح/الداكن، وملء الشاشة (F11).\n12) اضغط Esc للرجوع من الشاشات الفرعية، و F6 للوصول إلى القائمة العلوية.\n\nاختصارات لوحة المفاتيح:\nCtrl+N  تنزيل جديد\nCtrl+,  الإعدادات\nCtrl+D  قائمة التنزيلات\nCtrl+P  إيقاف/استئناف التنزيل الحالي\nF9  قراءة حالة التنزيل الحالية\nCtrl+Plus / Ctrl+Minus / Ctrl+0  تكبير / تصغير / إعادة ضبط العرض\nCtrl+MouseWheel  تكبير/تصغير العرض\nF11  ملء الشاشة\nEsc  إغلاق الشاشات الفرعية\nF1  المساعدة\nF6  الانتقال إلى القائمة العلوية"
            : "1) On the main screen, paste the media or file link, or drag and drop a link inside the window.\n2) Choose a format from the (Format) list: MP4 video (best, 1080p/720p/480p/360p) or audio MP3 / M4A / WAV / original audio.\n3) The button changes to (Start download); press it or press Enter.\n4) The download screen appears with progress, downloaded, remaining and speed.\n5) The screen reader announces download status automatically when it starts, changes stage, pauses, resumes, completes or fails. To hear the status at any time press F9 or choose (Downloads > Read download status).\n6) The download list appears on the side after the first download starts. Move between its rows with Up/Down arrows and the screen reader reads each download's name, status and progress. Toggle it from its button or Ctrl+D.\n7) Use Pause, Resume and Cancel buttons on the download screen.\n8) Configure language, save folder and updates from (File > Settings) or Ctrl+,\n9) From the (Updates) section in Settings you can enable automatic update checks, check manually, download the update from GitHub, and open the project repository on GitHub.\n10) The app checks GitHub for a newer version at startup (this can be disabled in Settings).\n11) From the (View) menu you can zoom the UI in/out (Ctrl+ + / - / 0), toggle light/dark theme, and go full screen (F11).\n12) Press Esc to go back from sub-screens, and F6 to reach the top menu.\n\nKeyboard shortcuts:\nCtrl+N  New download\nCtrl+,  Settings\nCtrl+D  Download list\nCtrl+P  Pause/resume current download\nF9  Read current download status\nCtrl+Plus / Ctrl+Minus / Ctrl+0  Zoom in / out / reset\nCtrl+MouseWheel  Zoom in/out\nF11  Full screen\nEsc  Close sub-screens\nF1  Help\nF6  Focus top menu",
        "AboutDesc" => IsArabic
            ? "إيزي داونلود - التنزيل السهل: برنامج تنزيل وسائط متعدد الصيغ (فيديو وصوت)، خفيف واحترافي، يدعم العربية والإنجليزية وإمكانية الوصول للمبصرين والمكفوفين."
            : "Easy Download - Simple Downloading: a lightweight, professional multi-format media downloader (video and audio) with Arabic/English support and accessibility for sighted and blind users.",
        "DeveloperBio" => IsArabic
            ? "فادي شحاته: مدرّب ومهتم بالتقنية وأدوات المكفوفين، ومبرمج ومطوّر برامج ومواقع ومبرمج بالذكاء الاصطناعي. يكتب في مدونته شروحات عملية عن البرمجة بالذكاء الاصطناعي وقارئ الشاشة NVDA وأدوات المكفوفين بأسلوب مبسّط وبالعربية. قناته على يوتيوب «Fady Shehata Tech» تضم أكثر من 2100 مشترك."
            : "Fady Shehata: a trainer focused on technology and blind-user tools, software and web developer, and AI programmer. He writes practical Arabic tutorials on AI programming, the NVDA screen reader and blind-user tools on his blog. His YouTube channel 'Fady Shehata Tech' has 2,100+ subscribers.",
        "AboutVersion" => IsArabic ? "الإصدار:" : "Version:",
        "AboutDeveloper" => IsArabic ? "المطور:" : "Developer:",
        "AboutBlog" => IsArabic ? "المدونة:" : "Blog:",
        "AboutGithub" => IsArabic ? "المستودع:" : "Repository:",
        "AboutContact" => IsArabic ? "التواصل:" : "Contact:",
        "AboutLinksTitle" => IsArabic ? "روابط التواصل والمتابعة:" : "Contact and follow links:",
        "AboutInfoHint" => IsArabic ? "تنقّل بين سطور البيانات بالأعلى والأسفل، واضغط Enter لفتح الروابط." : "Move between the data rows with Up/Down arrows, and press Enter to open links.",
        "AboutCopyright" => IsArabic ? "جميع الحقوق محفوظة © 2026 فادي شحاته" : "All rights reserved © 2026 Fady Shehata",
        "LinkYoutube" => "YouTube",
        "LinkGithub" => "GitHub",
        "LinkTiktok" => "TikTok",
        "OpenLinkError" => IsArabic ? "تعذر فتح الرابط في المتصفح." : "Could not open the link in the browser.",
        "SettingsFormat" => IsArabic ? "الصيغة الافتراضية:" : "Default format:",
        "SettingsTheme" => IsArabic ? "المظهر الداكن" : "Dark theme",
        "SettingsAboutHeader" => IsArabic ? "حول المطور" : "About the developer",
        "Close" => IsArabic ? "إغلاق" : "Close",
        "LicenseBody" => LicenseText(),

        // History
        "HistoryTitle" => IsArabic ? "سجل التنزيلات" : "Download history",
        "HistoryEmpty" => IsArabic ? "لا يوجد سجل بعد." : "No history yet.",
        "ClearHistory" => IsArabic ? "مسح السجل" : "Clear history",
        "ClearHistoryConfirm" => IsArabic ? "هل تريد مسح سجل التنزيلات؟" : "Clear download history?",
        "HistoryCleared" => IsArabic ? "تم مسح السجل." : "History cleared.",
        "ColDate" => IsArabic ? "التاريخ" : "Date",
        "ColFile" => IsArabic ? "الملف" : "File",
        "ColStatus" => IsArabic ? "الحالة" : "Status",
        "ColUrl" => IsArabic ? "الرابط" : "URL",
        "ColFolder" => IsArabic ? "المجلد" : "Folder",
        "FolderLabel" => IsArabic ? "مجلد الحفظ:" : "Save folder:",

        // States / messages
        "Ready" => IsArabic ? "جاهز." : "Ready.",
        "NoActiveDownload" => IsArabic ? "لا يوجد تنزيل نشط." : "No active download.",
        "StatusQueued" => IsArabic ? "في الانتظار" : "Queued",
        "StatusResolving" => IsArabic ? "جاري تجهيز الرابط..." : "Preparing link...",
        "StatusDownloading" => IsArabic ? "جاري التنزيل" : "Downloading",
        "StatusMerging" => IsArabic ? "جاري دمج الملفات..." : "Merging files...",
        "StatusPaused" => IsArabic ? "متوقف مؤقتاً" : "Paused",
        "StatusDone" => IsArabic ? "اكتمل" : "Completed",
        "StatusFailed" => IsArabic ? "فشل" : "Failed",
        "StatusCanceled" => IsArabic ? "ملغي" : "Canceled",
        "InvalidUrl" => IsArabic ? "أدخل رابط HTTP أو HTTPS صالحاً." : "Enter a valid HTTP or HTTPS URL.",
        "Added" => IsArabic ? "تمت إضافة الرابط وبدأ التنزيل." : "Link added and download started.",
        "DoneMsg" => IsArabic ? "اكتمل التنزيل." : "Download completed.",
        "DoneMsgDetail" => IsArabic ? "{0} — اكتمل التنزيل — حُفظ في: {1}" : "{0} — download completed — saved to: {1}",
        "FailedMsgDetail" => IsArabic ? "{0} — فشل التنزيل: {1}" : "{0} — download failed: {1}",
        "CancelMsg" => IsArabic ? "تم إلغاء التنزيل." : "Download canceled.",
        "CancelMsgDetail" => IsArabic ? "{0} — تم إلغاء التنزيل." : "{0} — download canceled.",
        "PauseMsg" => IsArabic ? "تم إيقاف التنزيل مؤقتاً." : "Download paused.",
        "PauseMsgDetail" => IsArabic ? "{0} — تم الإيقاف المؤقت." : "{0} — paused.",
        "ResumeMsg" => IsArabic ? "تم استئناف التنزيل." : "Download resumed.",
        "ResumeMsgDetail" => IsArabic ? "{0} — تم استئناف التنزيل." : "{0} — download resumed.",
        "DownloadStartedAnnounce" => IsArabic ? "بدأ تنزيل: {0}" : "Download started: {0}",
        "JobStageAnnounce" => IsArabic ? "{0}: {1}" : "{0}: {1}",
        "ProgressMilestoneAnnounce" => IsArabic ? "{0} — {1}%" : "{0} — {1}%",
        "SelectItem" => IsArabic ? "اختر عنصراً من قائمة التنزيلات أولاً." : "Choose an item from the download list first.",
        "SpeedUnit" => IsArabic ? "/ث" : "/s",
        "Unknown" => IsArabic ? "غير معروف" : "Unknown",
        "OpenFolderError" => IsArabic ? "تعذر فتح المجلد." : "Could not open the folder.",
        "ExtractError" => IsArabic ? "تعذر تنزيل الرابط. تأكد من صحة الرابط ومن توفر yt-dlp و FFmpeg بجوار البرنامج." : "Could not download the link. Check the URL and that yt-dlp and FFmpeg are available beside the app.",
        "ToolMissing" => IsArabic ? "المحرك yt-dlp غير موجود بجوار البرنامج." : "The yt-dlp engine is not available beside the app.",
        "FfmpegMissingNote" => IsArabic ? "FFmpeg مطلوب لدمج الفيديو والصوت وتحويل الصيغ الصوتية." : "FFmpeg is needed to merge video/audio and convert audio formats.",
        "UrlEmpty" => IsArabic ? "الصق رابطاً أولاً." : "Paste a link first.",
        "OpenFile" => IsArabic ? "فتح الملف" : "Open file",
        "DownloadListCount" => IsArabic ? "قائمة التنزيلات ({0})" : "Download list ({0})",
        "AutoPaused" => IsArabic ? "إيقاف مؤقت" : "Pause",
        "Playlist" => IsArabic ? "قائمة تشغيل" : "Playlist",
        "Waiting" => IsArabic ? "بانتظار تنزيل آخر..." : "Waiting for another download...",
        "ConfirmExit" => IsArabic ? "هناك تنزيل نشط. هل تريد إلغاءه والخروج؟" : "There is an active download. Cancel it and exit?",
        "ZoomChanged" => IsArabic ? "مستوى العرض: {0}%" : "Zoom level: {0}%",
        "ThemeDark" => IsArabic ? "المظهر الداكن" : "Dark theme",
        "ThemeLight" => IsArabic ? "المظهر الفاتح" : "Light theme",
        "FullscreenOn" => IsArabic ? "ملء الشاشة" : "Full screen",
        "FullscreenOff" => IsArabic ? "استعادة النافذة" : "Window restored",
        _ => key
    };

    public string Format(string key, params object[] args)
        => string.Format(this[key], args);

    private string LicenseText() => IsArabic
        ? "اتفاقية ترخيص استخدام برنامج إيزي داونلود - التنزيل السهل\n\nالمطور: فادي شحاته (Fady Shehata)\nالمدونة: https://eng-fadyshehata.blogspot.com/\nفيسبوك: https://fb.com/fady.shehata.eg\nتليجرام: https://t.me/fady_shehata\nGitHub: https://github.com/fady-shehata0/Easy-Download\nالإصدار: " + AppInfo.Version + "\n\n1) يُرخَّص لك استخدام هذا البرنامج للاستخدام الشخصي أو غير التجاري على أجهزة تملكها أو تديرها.\n2) البرنامج يُقدَّم \"كما هو\" دون أي ضمانات صريحة أو ضمنية، والمطور غير مسؤول عن أي أضرار مباشرة أو غير مباشرة ناتجة عن الاستخدام.\n3) يُمنع إعادة بيع البرنامج أو توزيعه كمنتج تجاري دون إذن كتابي من المطور.\n4) يجب احترام حقوق الملكية الفكرية وحقوق النشر للمحتوى الذي تنزّله، وأنت المسؤول وحدك عن التأكد من مشروعية تنزيل المحتوى.\n5) الأدوات المساعدة المرفقة: yt-dlp (ترخيص Unlicense) و FFmpeg (ترخيص GPL/LGPL حسب البناء)، وتخضع لتراخيصها الخاصة المذكورة في مواقعها الرسمية.\n6) باستخدامك البرنامج فإنك توافق على شروط هذه الاتفاقية.\n\nCopyright © 2026 Fady Shehata. All rights reserved."
        : "Easy Download - Simple Downloading — License Agreement\n\nDeveloper: Fady Shehata\nBlog: https://eng-fadyshehata.blogspot.com/\nFacebook: https://fb.com/fady.shehata.eg\nTelegram: https://t.me/fady_shehata\nGitHub: https://github.com/fady-shehata0/Easy-Download\nVersion: " + AppInfo.Version + "\n\n1) This software is licensed for personal, non-commercial use on computers you own or manage.\n2) The software is provided \"AS IS\" without warranties of any kind, express or implied. The developer is not liable for any direct or indirect damages arising from its use.\n3) You may not resell or redistribute this software as a commercial product without the developer's written permission.\n4) You must respect intellectual property and copyright laws for any content you download. You are solely responsible for ensuring you have the right to download that content.\n5) Bundled helper tools: yt-dlp (Unlicense) and FFmpeg (GPL/LGPL depending on the build) are subject to their own licenses listed on their official websites.\n6) By using this software you agree to the terms of this license.\n\nCopyright © 2026 Fady Shehata. All rights reserved.";
}
