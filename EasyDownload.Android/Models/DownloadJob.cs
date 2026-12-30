namespace EasyDownload.Mobile.Models;

public enum JobState
{
    Queued,
    Resolving,
    Downloading,
    Paused,
    Completed,
    Failed,
    Canceled
}

public sealed class DownloadJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Url { get; set; } = "";
    public string Name { get; set; } = "";
    public JobState State { get; set; } = JobState.Queued;
    public string Status { get; set; } = "";
    public double Progress { get; set; }
    public string ProgressText { get; set; } = "0%";
    public long BytesReceived { get; set; }
    public long TotalBytes { get; set; }
    public string DownloadedText { get; set; } = "";
    public string SpeedText { get; set; } = "";
    public string TemporaryPath { get; set; } = "";
    public string PublicUri { get; set; } = "";
    public string MimeType { get; set; } = "";
    public string FormatKey { get; set; } = "best";
    public string EngineProcessId { get; set; } = "";
    public bool IsMediaDownload { get; set; }
    public string Error { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public CancellationTokenSource? Cancellation { get; set; }
}

public sealed class HistoryEntry
{
    public DateTime Date { get; set; }
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public string Status { get; set; } = "";
    public string PublicUri { get; set; } = "";
    public string MimeType { get; set; } = "";
}
