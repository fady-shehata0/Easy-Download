namespace EasyDownload.Services;

public static class ErrorTranslator
{
    private sealed record Rule(string Key, params string[] Patterns);

    private static readonly Rule[] Rules =
    [
        new("ErrorVideoDeleted", "video unavailable", "this video has been removed", "this video is no longer available", "video has been removed", "has been deleted"),
        new("ErrorPrivate", "private video", "this video is private", "video is private", "login required: private"),
        new("ErrorGeoBlocked", "not available in your country", "not available in this country", "geo restricted", "geographic restrictions", "blocked in your country"),
        new("ErrorLoginRequired", "sign in to confirm", "login required", "requires authentication", "please sign in", "this content is age restricted"),
        new("ErrorBadUrl", "unsupported url", "invalid url", "unable to extract", "no video formats found", "enter a valid HTTP"),
        new("ErrorAccessDenied", "http error 401", "http error 403", "forbidden", "unauthorized", "access denied"),
        new("ErrorNetwork", "unable to download", "connection reset", "connection refused", "timed out", "timeout", "network is unreachable", "name resolution", "http error 5", "temporary failure"),
        new("ErrorDiskFull", "no space left on device", "disk full", "insufficient disk space", "not enough space"),
        new("ErrorFfmpegMissing", "ffmpeg not found", "ffmpeg is not installed", "ffmpeg location", "this format requires FFmpeg"),
        new("ErrorFormatUnavailable", "requested format is not available", "requested format not available", "no such format", "format is not available", "format not available", "only images are available")
    ];

    public static string Translate(string raw, AppLocalization localization)
    {
        if (string.IsNullOrWhiteSpace(raw)) return localization["ErrorGeneric"];
        foreach (var rule in Rules)
        {
            if (rule.Patterns.Any(pattern => raw.Contains(pattern, StringComparison.OrdinalIgnoreCase)))
                return localization[rule.Key];
        }
        return localization["ErrorGeneric"];
    }
}
