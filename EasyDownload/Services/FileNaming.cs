using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace EasyDownload.Services;

public static class FileNaming
{
    public static string DecodeContentDispositionName(string raw)
    {
        var value = (raw ?? "").Trim().Trim('"');
        const string prefix = "UTF-8''";
        if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            value = value[prefix.Length..];
        try
        {
            return Uri.UnescapeDataString(value);
        }
        catch (UriFormatException)
        {
            return value;
        }
    }

    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    public static string Sanitize(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        var sanitized = name.Trim().Trim('"', '\'');
        foreach (var c in Path.GetInvalidFileNameChars())
            sanitized = sanitized.Replace(c, '_');
        sanitized = Regex.Replace(sanitized, @"\s+", " ").Trim().TrimEnd('.', ' ');
        if (sanitized.Length > 150)
        {
            sanitized = string.Concat(sanitized.EnumerateRunes().Take(150).Select(r => r.ToString()));
            sanitized = sanitized.TrimEnd('.', ' ');
        }
        var firstDot = sanitized.IndexOf('.');
        var stem = firstDot >= 0 ? sanitized[..firstDot] : sanitized;
        if (ReservedDeviceNames.Contains(stem))
            sanitized = "_" + sanitized;
        return sanitized;
    }

    public static string UniquePath(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return path;
        var directory = Path.GetDirectoryName(path) ?? ".";
        var baseName = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        for (var index = 1; index < 10_000; index++)
        {
            var candidate = Path.Combine(directory, $"{baseName} ({index}){extension}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
        }
        return Path.Combine(directory, $"{baseName}_{Guid.NewGuid():N}{extension}");
    }

    public static string? ExtensionFromMime(string? mime)
    {
        if (string.IsNullOrWhiteSpace(mime)) return null;
        var value = mime.Split(';')[0].Trim().ToLowerInvariant();
        // Video
        if (value == "video/mp4") return ".mp4";
        if (value == "video/webm") return ".webm";
        if (value == "video/x-matroska") return ".mkv";
        if (value == "video/quicktime") return ".mov";
        if (value == "video/x-msvideo") return ".avi";
        if (value.StartsWith("video/", StringComparison.Ordinal)) return ".mp4";
        // Audio
        if (value == "audio/mp4" || value == "audio/x-m4a") return ".m4a";
        if (value == "audio/mpeg") return ".mp3";
        if (value == "audio/webm") return ".webm";
        if (value == "audio/ogg") return ".ogg";
        if (value == "audio/opus") return ".opus";
        if (value == "audio/flac") return ".flac";
        if (value == "audio/wav" || value == "audio/x-wav") return ".wav";
        if (value == "audio/aac") return ".aac";
        if (value.StartsWith("audio/", StringComparison.Ordinal)) return ".mp3";
        // Images
        if (value == "image/jpeg") return ".jpg";
        if (value == "image/png") return ".png";
        if (value == "image/gif") return ".gif";
        if (value == "image/webp") return ".webp";
        if (value == "image/svg+xml") return ".svg";
        if (value == "image/bmp") return ".bmp";
        if (value == "image/x-icon" || value == "image/vnd.microsoft.icon") return ".ico";
        if (value == "image/avif") return ".avif";
        if (value == "image/heic") return ".heic";
        if (value == "image/tiff") return ".tiff";
        // Archives
        if (value is "application/zip" or "application/x-zip-compressed") return ".zip";
        if (value is "application/x-rar-compressed" or "application/vnd.rar") return ".rar";
        if (value == "application/x-7z-compressed") return ".7z";
        if (value is "application/gzip" or "application/x-gzip") return ".gz";
        if (value == "application/x-tar") return ".tar";
        if (value == "application/x-bzip2") return ".bz2";
        if (value == "application/x-xz") return ".xz";
        if (value == "application/x-iso9660-image") return ".iso";
        if (value == "application/x-apple-diskimage") return ".dmg";
        // Documents
        if (value == "application/pdf") return ".pdf";
        if (value == "application/msword") return ".doc";
        if (value == "application/vnd.openxmlformats-officedocument.wordprocessingml.document") return ".docx";
        if (value == "application/vnd.ms-excel") return ".xls";
        if (value == "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet") return ".xlsx";
        if (value == "application/vnd.ms-powerpoint") return ".ppt";
        if (value == "application/vnd.openxmlformats-officedocument.presentationml.presentation") return ".pptx";
        if (value == "application/rtf") return ".rtf";
        if (value == "application/epub+zip") return ".epub";
        if (value == "application/json") return ".json";
        if (value == "application/xml" || value == "text/xml") return ".xml";
        if (value == "text/csv") return ".csv";
        if (value == "text/markdown") return ".md";
        if (value == "text/plain") return ".txt";
        // Programs
        if (value is "application/x-msdownload" or "application/vnd.microsoft.portable-executable") return ".exe";
        if (value == "application/x-msi") return ".msi";
        if (value == "application/vnd.android.package-archive") return ".apk";
        if (value == "application/x-debian-package") return ".deb";
        if (value == "application/x-rpm") return ".rpm";
        if (value == "application/java-archive") return ".jar";
        return null;
    }
}
