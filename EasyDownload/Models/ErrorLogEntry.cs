using EasyDownload.Services;

namespace EasyDownload.Models;

public enum ErrorLogLevel
{
    Info,
    Warning,
    Error
}

/// <summary>Persistent diagnostic entry reviewed by the user in the Error Log window.</summary>
public sealed class ErrorLogEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.Now;
    public ErrorLogLevel Level { get; set; } = ErrorLogLevel.Error;
    public string Source { get; set; } = "";
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public string Message { get; set; } = "";
    public string TechnicalDetails { get; set; } = "";

    public string TimestampText => Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");

    public string LevelText => Level switch
    {
        ErrorLogLevel.Warning => AppLocalization.Instance["LogLevelWarning"],
        ErrorLogLevel.Info => AppLocalization.Instance["LogLevelInfo"],
        _ => AppLocalization.Instance["LogLevelError"]
    };

    public string LevelBadge => Level switch
    {
        ErrorLogLevel.Warning => "⚠",
        ErrorLogLevel.Info => "ℹ",
        _ => "✖"
    };

    public string AccessibleSummary
    {
        get
        {
            var parts = new List<string> { LevelText, TimestampText };
            if (!string.IsNullOrWhiteSpace(Source)) parts.Add(Source);
            if (!string.IsNullOrWhiteSpace(Title)) parts.Add(Title);
            if (!string.IsNullOrWhiteSpace(Message)) parts.Add(Message);
            if (!string.IsNullOrWhiteSpace(Url)) parts.Add(Url);
            return string.Join(" — ", parts);
        }
    }
}
