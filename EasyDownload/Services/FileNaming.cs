using System.IO;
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

    public static string Sanitize(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        var sanitized = name.Trim().Trim('"', '\'');
        foreach (var c in Path.GetInvalidFileNameChars())
            sanitized = sanitized.Replace(c, '_');
        sanitized = Regex.Replace(sanitized, @"\s+", " ").Trim().TrimEnd('.', ' ');
        if (sanitized.Length > 150) sanitized = sanitized[..150].TrimEnd();
        return sanitized;
    }

    public static string UniquePath(string path)
    {
        if (!File.Exists(path)) return path;
        var directory = Path.GetDirectoryName(path) ?? ".";
        var baseName = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        for (var index = 1; index < 10_000; index++)
        {
            var candidate = Path.Combine(directory, $"{baseName} ({index}){extension}");
            if (!File.Exists(candidate)) return candidate;
        }
        return Path.Combine(directory, $"{baseName}_{Guid.NewGuid():N}{extension}");
    }

    public static string? ExtensionFromMime(string? mime)
    {
        if (string.IsNullOrWhiteSpace(mime)) return null;
        var value = mime.ToLowerInvariant();
        if (value.Contains("video/mp4")) return ".mp4";
        if (value.Contains("audio/mp4")) return ".m4a";
        if (value.Contains("audio/mpeg")) return ".mp3";
        if (value.Contains("audio/webm") || value.Contains("video/webm")) return ".webm";
        if (value.Contains("video/")) return ".mp4";
        if (value.Contains("audio/")) return ".mp3";
        if (value.Contains("image/jpeg")) return ".jpg";
        if (value.Contains("image/png")) return ".png";
        if (value.Contains("application/pdf")) return ".pdf";
        if (value.Contains("application/zip")) return ".zip";
        return null;
    }
}
