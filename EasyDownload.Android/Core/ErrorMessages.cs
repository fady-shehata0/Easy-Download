using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;

namespace EasyDownload.Mobile.Core;

public enum DownloadErrorKind
{
    Unknown,
    Network,
    InsecureLink,
    Timeout,
    Ssl,
    Forbidden,
    NotFound,
    RateLimited,
    ServerError,
    HttpError,
    NotAFile,
    NoSpace,
    Permission,
    Storage,
    AppStorage,
    BotCheck,
    LoginRequired,
    Private,
    GeoBlocked,
    Unavailable,
    Unsupported,
    FormatUnavailable,
    Processing,
    OutputMissing,
    Engine
}

public sealed class DownloadException(
    DownloadErrorKind kind,
    long? requiredBytes = null,
    long? availableBytes = null,
    Exception? inner = null) : Exception(kind.ToString(), inner)
{
    public DownloadErrorKind Kind { get; } = kind;
    public long? RequiredBytes { get; } = requiredBytes;
    public long? AvailableBytes { get; } = availableBytes;
}

/// <summary>Turns exceptions and yt-dlp output into messages that say what happened and what to do next.</summary>
public static class ErrorMessages
{
    public static string Describe(Exception exception, bool arabic)
    {
        var known = exception as DownloadException;
        return Describe(Classify(exception), arabic, known?.RequiredBytes, known?.AvailableBytes);
    }

    public static DownloadErrorKind Classify(Exception exception)
    {
        if (exception is DownloadException known)
            return known.Kind;

        for (var current = exception; current is not null; current = current.InnerException)
        {
            // Java exceptions cannot be referenced from this shared file, so they are matched by name.
            var type = current.GetType().FullName ?? "";
            if (IsDiskFull(current.Message))
                return DownloadErrorKind.NoSpace;
            if (current.Message.Contains("Cleartext", StringComparison.OrdinalIgnoreCase))
                return DownloadErrorKind.InsecureLink;
            if (current is AuthenticationException || type.Contains("Ssl", StringComparison.OrdinalIgnoreCase))
                return DownloadErrorKind.Ssl;
            if (current is TimeoutException or TaskCanceledException ||
                type.Contains("SocketTimeout", StringComparison.Ordinal))
                return DownloadErrorKind.Timeout;
            if (current is HttpRequestException { StatusCode: { } status })
                return FromStatus(status);
            if (current is SocketException || type.StartsWith("Java.Net.", StringComparison.Ordinal))
                return DownloadErrorKind.Network;
            if (current is UnauthorizedAccessException ||
                type.EndsWith(".SecurityException", StringComparison.Ordinal))
                return DownloadErrorKind.Permission;
        }

        return exception switch
        {
            HttpRequestException or HttpIOException => DownloadErrorKind.Network,
            // Files are written through .NET streams; a Java IOException here comes from the network stream.
            _ when exception.GetType().FullName?.StartsWith("Java.IO.", StringComparison.Ordinal) == true =>
                DownloadErrorKind.Network,
            IOException => DownloadErrorKind.Storage,
            UriFormatException or NotSupportedException => DownloadErrorKind.Unsupported,
            _ => DownloadErrorKind.Unknown
        };
    }

    public static DownloadErrorKind ClassifyEngine(string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
            return DownloadErrorKind.Engine;

        // Warnings often mention ffmpeg or cookies without being the cause, so only ERROR lines count.
        var errors = string.Join('\n', output.Split('\n')
            .Where(line => line.TrimStart().StartsWith("ERROR", StringComparison.Ordinal)));
        var text = (errors.Length > 0 ? errors : output).ToLowerInvariant();

        bool Has(params string[] values) => values.Any(value => text.Contains(value, StringComparison.Ordinal));

        if (Has("requested format is not available")) return DownloadErrorKind.FormatUnavailable;
        if (IsDiskFull(text)) return DownloadErrorKind.NoSpace;
        if (Has("sign in to confirm", "not a bot", "captcha")) return DownloadErrorKind.BotCheck;
        if (Has("private video", "is private", "private account")) return DownloadErrorKind.Private;
        if (Has("logged-in", "logged in", "log in", "login", "sign in", "--cookies"))
            return DownloadErrorKind.LoginRequired;
        if (Has("in your country", "geo restrict", "geo-restrict", "from your location"))
            return DownloadErrorKind.GeoBlocked;
        if (Has("http error 429", "too many requests")) return DownloadErrorKind.RateLimited;
        if (Has("http error 403")) return DownloadErrorKind.Forbidden;
        if (Has("http error 404", "http error 410")) return DownloadErrorKind.NotFound;
        if (Has("unsupported url", "is not a valid url")) return DownloadErrorKind.Unsupported;
        if (Has("unavailable", "not available", "has been removed", "does not exist"))
            return DownloadErrorKind.Unavailable;
        if (Has("certificate", "ssl:")) return DownloadErrorKind.Ssl;
        if (Has("timed out")) return DownloadErrorKind.Timeout;
        if (Has("unable to download", "failed to resolve", "name or service", "connection", "network"))
            return DownloadErrorKind.Network;
        if (Has("ffmpeg", "ffprobe", "postprocessing", "merg")) return DownloadErrorKind.Processing;
        return DownloadErrorKind.Engine;
    }

    /// <summary>Replaces raw text saved by older builds with a readable message.</summary>
    public static string Sanitize(string stored, bool arabic) =>
        stored.Contains("ERROR:", StringComparison.Ordinal) ||
        stored.Contains("WARNING:", StringComparison.Ordinal) ||
        stored.Contains("Exception", StringComparison.Ordinal)
            ? Describe(ClassifyEngine(stored), arabic)
            : stored;

    public static string Describe(
        DownloadErrorKind kind,
        bool arabic,
        long? requiredBytes = null,
        long? availableBytes = null)
    {
        var (ar, en) = kind switch
        {
            DownloadErrorKind.Network => (
                "انقطع الاتصال بالإنترنت أو تعذر الوصول إلى الموقع. تأكد من الشبكة ثم اضغط استئناف.",
                "The connection failed. Check your internet, then press Resume."),
            DownloadErrorKind.InsecureLink => (
                "الرابط غير آمن (http) وأندرويد يمنعه. انسخ نسخة https من الرابط ثم أعد المحاولة.",
                "Android blocks this insecure (http) link. Copy the https version of the link and try again."),
            DownloadErrorKind.Timeout => (
                "استغرق الموقع وقتاً طويلاً ولم يرد. انتظر قليلاً ثم اضغط استئناف.",
                "The site took too long to respond. Wait a moment, then press Resume."),
            DownloadErrorKind.Ssl => (
                "تعذر إنشاء اتصال آمن بالموقع. تأكد من تاريخ ووقت الهاتف ثم أعد المحاولة.",
                "A secure connection could not be made. Check the phone's date and time, then retry."),
            DownloadErrorKind.Forbidden => (
                "الموقع رفض الوصول إلى هذا الرابط. قد يحتاج إلى تسجيل دخول؛ جرّب رابطاً عاماً آخر.",
                "The site refused access. It may require signing in; try another public link."),
            DownloadErrorKind.NotFound => (
                "الملف أو الصفحة غير موجودة. راجع الرابط وانسخه من جديد.",
                "The file or page was not found. Check the link and copy it again."),
            DownloadErrorKind.RateLimited => (
                "الموقع استقبل طلبات كثيرة. انتظر بضع دقائق ثم اضغط استئناف.",
                "The site received too many requests. Wait a few minutes, then press Resume."),
            DownloadErrorKind.ServerError => (
                "الموقع نفسه به عطل مؤقت. حاول مرة أخرى بعد قليل.",
                "The site has a temporary server problem. Try again later."),
            DownloadErrorKind.HttpError => (
                "الموقع رفض الطلب. راجع الرابط ثم أعد المحاولة.",
                "The site rejected the request. Check the link and retry."),
            DownloadErrorKind.NotAFile => (
                "الرابط يفتح صفحة ويب أو صفحة تسجيل دخول وليس ملفاً. افتحه في المتصفح وانسخ رابط الملف المباشر.",
                "The link opens a web or sign-in page, not a file. Open it in a browser and copy the direct file link."),
            DownloadErrorKind.NoSpace => (
                "لا توجد مساحة تخزين كافية. احذف بعض الملفات ثم اضغط استئناف.",
                "There is not enough storage space. Delete some files, then press Resume."),
            DownloadErrorKind.Permission => (
                "لا يملك التطبيق صلاحية الحفظ. اسمح بالوصول إلى الملفات من إعدادات الهاتف ثم أعد المحاولة.",
                "The app is not allowed to save files. Grant file access in the phone settings, then retry."),
            DownloadErrorKind.Storage => (
                "تعذر حفظ الملف. تأكد من وجود مساحة كافية ثم اضغط استئناف.",
                "The file could not be saved. Make sure there is free space, then press Resume."),
            DownloadErrorKind.AppStorage => (
                "تعذر الوصول إلى مساحة التطبيق. أعد تشغيل الهاتف ثم حاول مرة أخرى.",
                "App storage is not available. Restart the phone and try again."),
            DownloadErrorKind.BotCheck => (
                "الموقع طلب التحقق من أنك لست برنامجاً آلياً. حدّث محرك الوسائط من الإعدادات أو حاول لاحقاً.",
                "The site asked to confirm you are not a bot. Update the media engine in Settings or try later."),
            DownloadErrorKind.LoginRequired => (
                "هذا المحتوى يحتاج إلى تسجيل دخول. استخدم رابطاً عاماً متاحاً بدون حساب.",
                "This content requires signing in. Use a public link that works without an account."),
            DownloadErrorKind.Private => (
                "هذا المحتوى خاص. اطلب من صاحبه رابطاً عاماً.",
                "This content is private. Ask its owner for a public link."),
            DownloadErrorKind.GeoBlocked => (
                "هذا المحتوى محجوب في بلدك. جرّب رابطاً آخر.",
                "This content is blocked in your country. Try another link."),
            DownloadErrorKind.Unavailable => (
                "هذا المحتوى غير متاح، ربما حُذف. افتح الرابط في المتصفح للتأكد.",
                "This content is unavailable and may have been removed. Open the link in a browser to check."),
            DownloadErrorKind.Unsupported => (
                "هذا الرابط غير مدعوم. تأكد أنه رابط الفيديو أو الملف نفسه، أو حدّث محرك الوسائط.",
                "This link is not supported. Make sure it points to the video or file itself, or update the media engine."),
            DownloadErrorKind.FormatUnavailable => (
                "الجودة المطلوبة غير متاحة لهذا المحتوى. اختر «أفضل جودة» وأضف الرابط من جديد.",
                "The chosen quality is not available. Pick “Best quality” and add the link again."),
            DownloadErrorKind.Processing => (
                "تعذر دمج الفيديو أو تحويل الصوت. حدّث محرك الوسائط أو اختر صيغة أخرى.",
                "Merging or converting failed. Update the media engine or choose another format."),
            DownloadErrorKind.OutputMissing => (
                "انتهى المحرك دون إنشاء الملف. حدّث محرك الوسائط ثم أعد المحاولة.",
                "The engine finished without creating a file. Update the media engine and retry."),
            DownloadErrorKind.Engine => (
                "تعذر على المحرك تنزيل هذا الرابط. حدّث محرك الوسائط من الإعدادات ثم اضغط استئناف.",
                "The engine could not download this link. Update the media engine in Settings, then press Resume."),
            _ => (
                "حدث خطأ غير متوقع. اضغط استئناف، وإذا تكرر أعد فتح التطبيق.",
                "An unexpected error occurred. Press Resume; if it happens again, reopen the app.")
        };

        var message = arabic ? ar : en;
        if (requiredBytes is { } required)
            message += arabic ? $" المطلوب تقريباً {Size(required)}." : $" About {Size(required)} is needed.";
        if (availableBytes is { } available)
            message += arabic ? $" المتاح {Size(available)}." : $" {Size(available)} is free.";
        return message;
    }

    private static DownloadErrorKind FromStatus(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => DownloadErrorKind.Forbidden,
        HttpStatusCode.NotFound or HttpStatusCode.Gone => DownloadErrorKind.NotFound,
        HttpStatusCode.TooManyRequests => DownloadErrorKind.RateLimited,
        HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout => DownloadErrorKind.Timeout,
        >= HttpStatusCode.InternalServerError => DownloadErrorKind.ServerError,
        _ => DownloadErrorKind.HttpError
    };

    private static bool IsDiskFull(string message) =>
        message.Contains("ENOSPC", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("no space left", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("not enough space", StringComparison.OrdinalIgnoreCase);

    private static string Size(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = Math.Max(0, bytes);
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return $"{value:0.#} {units[unit]}";
    }
}
