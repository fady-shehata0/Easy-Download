using System.IO;
using System.Text.Json;
using EasyDownload.Models;

namespace EasyDownload.Services;

public sealed class PersistedDownloadJob
{
    public string Url { get; init; } = "";
    public string Name { get; init; } = "";
    public string FormatKey { get; init; } = "best";
    public JobState State { get; init; }
    public string FilePath { get; init; } = "";
    public string PlaylistItems { get; init; } = "";
    public bool PlaylistMode { get; init; }
    public string OutputFolder { get; init; } = "";
    public long BytesReceived { get; init; }
    public long? ExpectedBytes { get; init; }
    public string? ResumeETag { get; init; }
    public DateTimeOffset? ResumeLastModified { get; init; }
    public string CookiesBrowser { get; init; } = "none";
    public FileCategory Category { get; init; } = FileCategory.Other;
    public string CustomFileName { get; init; } = "";
    public bool IsDirectFile { get; init; }
}

public static class QueuePersistence
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly string[] AllowedBrowsers = ["none", "edge", "chrome", "firefox"];

    public static void Save(string path, IEnumerable<DownloadJob> jobs)
    {
        var entries = jobs
            .Where(job => job.State is JobState.Queued or JobState.Paused or JobState.Failed)
            .Select(job => new PersistedDownloadJob
            {
                Url = job.Url,
                Name = job.Name,
                FormatKey = job.FormatKey,
                State = job.State,
                FilePath = job.FilePath,
                PlaylistItems = job.PlaylistItems,
                PlaylistMode = job.PlaylistMode,
                OutputFolder = job.OutputFolder,
                BytesReceived = Math.Max(0, job.BytesReceived),
                ExpectedBytes = job.ExpectedBytes is > 0 ? job.ExpectedBytes : null,
                ResumeETag = job.ResumeETag,
                ResumeLastModified = job.ResumeLastModified,
                CookiesBrowser = job.CookiesBrowser,
                Category = job.Category,
                CustomFileName = job.CustomFileName,
                IsDirectFile = job.IsDirectFile
            })
            .ToList();
        AtomicFile.WriteAllText(path, JsonSerializer.Serialize(entries, JsonOptions));
    }

    public static List<PersistedDownloadJob> Load(string path)
    {
        if (!File.Exists(path) && !File.Exists(path + ".bak")) return [];
        var text = AtomicFile.ReadAllTextWithBackup(path, out var error);
        if (text is null)
        {
            if (error != null) ErrorLogService.Instance.LogException(error, "Queue", "LoadQueue", path);
            return [];
        }
        try
        {
            var jobs = JsonSerializer.Deserialize<List<PersistedDownloadJob>>(text) ?? [];
            return jobs
                .Where(job => job.State is JobState.Queued or JobState.Paused or JobState.Failed)
                .Where(IsValid)
                .Select(Sanitize)
                .ToList();
        }
        catch (Exception ex)
        {
            ErrorLogService.Instance.LogException(ex, "Queue", "LoadQueue", path);
            return [];
        }
    }

    private static bool IsValid(PersistedDownloadJob job)
    {
        return !string.IsNullOrWhiteSpace(job.Url);
    }

    private static PersistedDownloadJob Sanitize(PersistedDownloadJob job)
    {
        var browser = AllowedBrowsers.Contains(job.CookiesBrowser ?? "", StringComparer.OrdinalIgnoreCase)
            ? (job.CookiesBrowser ?? "none").ToLowerInvariant()
            : "none";
        var playlistItems = job.PlaylistItems ?? "";
        if (!System.Text.RegularExpressions.Regex.IsMatch(playlistItems, @"^[0-9,\-\s:]*$"))
            playlistItems = "";
        var url = (job.Url ?? "").Trim();
        var outputFolder = (job.OutputFolder ?? "").Trim();
        var filePath = (job.FilePath ?? "").Trim();
        return new PersistedDownloadJob
        {
            Url = url,
            Name = FileNaming.Sanitize(job.Name) is { Length: > 0 } safeName ? safeName : "",
            FormatKey = job.FormatKey ?? "best",
            State = job.State,
            FilePath = filePath,
            PlaylistItems = playlistItems,
            PlaylistMode = job.PlaylistMode,
            OutputFolder = outputFolder,
            BytesReceived = Math.Max(0, job.BytesReceived),
            ExpectedBytes = job.ExpectedBytes is > 0 ? job.ExpectedBytes : null,
            ResumeETag = job.ResumeETag,
            ResumeLastModified = job.ResumeLastModified,
            CookiesBrowser = browser,
            Category = job.Category,
            CustomFileName = FileNaming.Sanitize(job.CustomFileName),
            IsDirectFile = job.IsDirectFile
        };
    }
}
