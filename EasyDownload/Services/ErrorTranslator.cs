namespace EasyDownload.Services;

public static class ErrorTranslator
{
    private sealed record Rule(string Key, params string[] Patterns);

    private static readonly Rule[] Rules =
    [
        new("ErrorIncompleteDownload", "incomplete download", "response ended prematurely"),
        new("ErrorWebPageNotFile", "web page returned instead of a file"),
        new("ErrorBotCheck", "sign in to confirm you're not a bot", "confirm you're not a bot", "not a bot"),
        new("ErrorContentExpired", "http error 410", "this content isn't available", "no longer available, try again later"),
        new("ErrorSsl", "certificate verify failed", "ssl: certificate", "ssl error"),
        new("ErrorFolderAccess", "access to the path", "permission denied", "unauthorizedaccessexception"),
        new("ErrorVideoDeleted", "video unavailable", "this video has been removed", "this video is no longer available", "video has been removed", "has been deleted"),
        new("ErrorPrivate", "private video", "this video is private", "video is private", "login required: private"),
        new("ErrorGeoBlocked", "not available in your country", "not available in this country", "geo restricted", "geographic restrictions", "blocked in your country"),
        new("ErrorLoginRequired", "sign in to confirm", "login required", "requires authentication", "please sign in", "this content is age restricted"),
        new("ErrorAccessDenied", "http error 401", "http error 403", "http error 403: forbidden", "http error 401: unauthorized", "http error 403: access denied", "unable to extract: http error 403", "unable to extract webpage: http error 403"),
        new("ErrorBadUrl", "unsupported url", "invalid url", "unable to extract", "no video formats found", "enter a valid HTTP"),
        new("ErrorRateLimited", "http error 429", "status 429"),
        new("ErrorNetwork", "unable to download", "connection reset", "connection refused", "timed out", "timeout", "network is unreachable", "name resolution", "http error 5", "temporary failure"),
        new("ErrorDiskFull", "no space left on device", "disk full", "insufficient disk space", "not enough space"),
        new("ErrorFfmpegMissing", "ffmpeg not found", "ffmpeg is not installed", "ffmpeg location", "this format requires FFmpeg"),
        new("ErrorFormatUnavailable", "requested format is not available", "requested format not available", "no such format", "format is not available", "format not available", "only images are available")
    ];

    public static string Translate(string raw, AppLocalization localization)
    {
        if (string.IsNullOrWhiteSpace(raw)) return localization["ErrorGeneric"];
        var match = Rules
            .SelectMany(rule => rule.Patterns
                .Where(pattern => raw.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                .Select(pattern => (rule, pattern)))
            .OrderByDescending(x => x.pattern.Length)
            .FirstOrDefault();
        if (match.rule is not null) return localization[match.rule.Key];
        return localization["ErrorGeneric"];
    }
}
