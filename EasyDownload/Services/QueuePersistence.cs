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
                BytesReceived = job.BytesReceived,
                ExpectedBytes = job.ExpectedBytes,
                ResumeETag = job.ResumeETag,
                ResumeLastModified = job.ResumeLastModified,
                CookiesBrowser = job.CookiesBrowser,
                Category = job.Category,
                CustomFileName = job.CustomFileName,
                IsDirectFile = job.IsDirectFile
            });
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(entries, JsonOptions));
    }

    public static List<PersistedDownloadJob> Load(string path)
    {
        if (!File.Exists(path)) return [];
        var jobs = JsonSerializer.Deserialize<List<PersistedDownloadJob>>(File.ReadAllText(path)) ?? [];
        return jobs.Where(job => job.State is JobState.Queued or JobState.Paused or JobState.Failed).ToList();
    }
}
