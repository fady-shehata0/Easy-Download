using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Net;
using EasyDownload.Models;
using EasyDownload.Services;
using Xunit;

namespace EasyDownload.Tests;

public sealed class ImprovementTests
{
    [Theory]
    [InlineData(0, 10, 10)]
    [InlineData(9.9, 10, 10)]
    [InlineData(10, 10, 20)]
    [InlineData(24.9, 10, 30)]
    [InlineData(25, 25, 50)]
    [InlineData(99, 25, 100)]
    [InlineData(100, 10, 100)]
    public void AnnouncementPolicy_ReturnsNextMilestone(double progress, int step, int expected)
        => Assert.Equal(expected, AnnouncementPolicy.NextMilestone(progress, step));

    [Fact]
    public void AnnouncementPolicy_InvalidStep_Throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => AnnouncementPolicy.NextMilestone(10, 0));

    [Theory]
    [InlineData("", "")]
    [InlineData("  ملف  عربي.mp4  ", "ملف عربي.mp4")]
    [InlineData("folder/name.mp4", "folder_name.mp4")]
    [InlineData("report%20final.pdf", "report%20final.pdf")]
    [InlineData("name.", "name")]
    public void FileNaming_Sanitize_RemovesUnsafeCharacters(string input, string expected)
        => Assert.Equal(expected, FileNaming.Sanitize(input));

    [Theory]
    [InlineData("UTF-8''%D9%85%D9%84%D9%81.mp4", "ملف.mp4")]
    [InlineData("UTF-8''lecture%20one.mp4", "lecture one.mp4")]
    [InlineData("ملف.mp4", "ملف.mp4")]
    [InlineData("clip%2520name.mp4", "clip%20name.mp4")]
    public void FileNaming_DecodeContentDisposition_DecodesRfc5987(string input, string expected)
        => Assert.Equal(expected, FileNaming.DecodeContentDispositionName(input));

    [Theory]
    [InlineData(null, null)]
    [InlineData("video/mp4", ".mp4")]
    [InlineData("audio/mp4", ".m4a")]
    [InlineData("audio/mpeg", ".mp3")]
    [InlineData("application/pdf", ".pdf")]
    [InlineData("application/octet-stream", null)]
    public void FileNaming_ExtensionFromMime_MapsKnownTypes(string? mime, string? expected)
        => Assert.Equal(expected, FileNaming.ExtensionFromMime(mime));

    [Fact]
    public void FileNaming_UniquePath_AvoidsExistingName()
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "file.mp4");
            File.WriteAllText(path, "x");
            Assert.Equal(Path.Combine(folder, "file (1).mp4"), FileNaming.UniquePath(path));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Theory]
    [InlineData(0, HttpStatusCode.OK, null, ResumeAction.StartOver)]
    [InlineData(10, HttpStatusCode.PartialContent, 10, ResumeAction.Append)]
    [InlineData(10, HttpStatusCode.OK, 10, ResumeAction.StartOver)]
    [InlineData(10, HttpStatusCode.RequestedRangeNotSatisfiable, 10, ResumeAction.Completed)]
    [InlineData(10, HttpStatusCode.RequestedRangeNotSatisfiable, 12, ResumeAction.StartOver)]
    [InlineData(10, HttpStatusCode.RequestedRangeNotSatisfiable, 0, ResumeAction.StartOver)]
    [InlineData(10, HttpStatusCode.RequestedRangeNotSatisfiable, null, ResumeAction.StartOver)]
    [InlineData(10, HttpStatusCode.BadRequest, 0, ResumeAction.StartOver)]
    public void RetryPolicy_Decide_UsesHttpSemantics(long existing, HttpStatusCode status, int? length, ResumeAction expected)
        => Assert.Equal(expected, RetryPolicy.Decide(existing, status, length.HasValue ? length.Value : null).Action);

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    public void RetryPolicy_NetworkExceptions_RetryAtMostThreeTimes(int attempt, bool expected)
        => Assert.Equal(expected, RetryPolicy.ShouldRetry(new HttpRequestException(), attempt));

    [Fact]
    public void RetryPolicy_Http404_IsNotRetried()
        => Assert.False(RetryPolicy.ShouldRetry(new InvalidOperationException(), 1));

    [Fact]
    public void BuildPlaylistItems_UsesOnlySelectedEntriesInOrder()
    {
        var entries = Enumerable.Range(1, 5).Select(number => new PlaylistEntry
        {
            Number = number,
            IsSelected = number is 2 or 4 or 5
        }).ToList();
        Assert.Equal("2,4,5", PlaylistMetadata.BuildPlaylistItems(entries));
    }

    [Theory]
    [InlineData("best", 3_000_000, 3)]
    [InlineData("1080", 3_000_000, 3)]
    [InlineData("mp3", 390_000, 3)]
    [InlineData("m4a", 390_000, 3)]
    [InlineData("audio", 390_000, 3)]
    public void PlaylistEstimate_UsesFormatAndKnownDurations(string format, long expectedSize, int expectedKnown)
    {
        var metadata = new PlaylistMetadata
        {
            Entries =
            [
                new PlaylistEntry { DurationSeconds = 1 },
                new PlaylistEntry { DurationSeconds = 2 },
                new PlaylistEntry { DurationSeconds = null }
            ]
        };
        Assert.Equal(expectedSize, metadata.EstimateSizeBytes(format));
        Assert.Equal(expectedKnown - 1, metadata.KnownDurationCount);
    }

    [Theory]
    [InlineData("none", false)]
    [InlineData("", false)]
    [InlineData("edge", true)]
    [InlineData("chrome", true)]
    [InlineData("firefox", true)]
    public void YtDlpArguments_AddsBrowserCookiesOnlyWhenEnabled(string browser, bool expected)
    {
        var args = DownloadService.BuildYtDlpArguments("best", null, "https://example.test", @"C:\Downloads", "missing",
            cookiesBrowser: browser);
        Assert.Equal(expected, args.Contains("--cookies-from-browser"));
        if (expected) Assert.Contains(browser, args);
    }

    [Fact]
    public async Task DownloadQueue_ProcessesItemsAddedDuringFinalJob()
    {
        var jobs = new ObservableCollection<DownloadJob>();
        var processed = new List<Guid>();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queue = new DownloadQueue(async job =>
        {
            processed.Add(job.Id);
            if (processed.Count == 1)
            {
                jobs.Add(new DownloadJob { State = JobState.Queued });
                completion.SetResult();
            }
            await Task.Yield();
            job.State = JobState.Completed;
        });
        jobs.Add(new DownloadJob { State = JobState.Queued });
        await queue.ProcessAsync(jobs);
        await completion.Task;
        Assert.Equal(2, processed.Count);
        Assert.Equal(2, processed.Distinct().Count());
    }

    [Fact]
    public void DownloadJob_RowName_IsStableDuringProgressUpdates()
    {
        var job = new DownloadJob { Name = "Lecture", FormatLabel = "MP3" };
        var nameChanges = 0;
        job.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(DownloadJob.RowName)) nameChanges++;
        };
        for (var index = 0; index < 100; index++) job.ProgressText = index + "%";
        Assert.Equal(0, nameChanges);
    }

    [Fact]
    public void DownloadJob_RowStatus_ThrottlesProgressChanges()
    {
        var job = new DownloadJob();
        var changes = 0;
        job.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(DownloadJob.RowStatus)) changes++;
        };
        for (var index = 0; index < 100; index++) job.ProgressText = index + "%";
        Assert.InRange(changes, 1, 2);
    }

    [Fact]
    public void ClipboardPolicy_Normalize_UsesHashesCapsAndDeduplicates()
    {
        var urls = Enumerable.Range(1, 60).Select(index => $"https://example.test/{index}");
        var result = ClipboardPolicy.Normalize(urls.Append("https://example.test/60"));
        Assert.Equal(50, result.Count);
        Assert.All(result, hash => Assert.Equal(64, hash.Length));
        Assert.Equal(50, result.Distinct().Count());
        Assert.DoesNotContain("https://", string.Join("", result), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void QueuePersistence_RoundTripsOnlyUnfinishedJobs()
    {
        var path = Path.GetTempFileName();
        try
        {
            var jobs = new[]
            {
                new DownloadJob { Url = "queued", State = JobState.Queued, FilePath = "a.part", BytesReceived = 10 },
                new DownloadJob { Url = "paused", State = JobState.Paused },
                new DownloadJob { Url = "failed", State = JobState.Failed },
                new DownloadJob { Url = "done", State = JobState.Completed },
                new DownloadJob { Url = "canceled", State = JobState.Canceled }
            };
            QueuePersistence.Save(path, jobs);
            var loaded = QueuePersistence.Load(path);
            Assert.Equal(3, loaded.Count);
            Assert.Equal("a.part", loaded[0].FilePath);
            Assert.Equal(10, loaded[0].BytesReceived);
            Assert.DoesNotContain(loaded, job => job.State is JobState.Completed or JobState.Canceled);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void MissingLocalizationKey_HasVisibleMarker()
    {
        var localization = AppLocalization.Instance;
        Assert.StartsWith("!", localization["DefinitelyMissingKey"]);
    }

    [Fact]
    public void PlaylistEntry_MissingDuration_UsesExplicitUnavailableText()
    {
        var localization = AppLocalization.Instance;
        Assert.Equal(localization["DurationUnavailable"], new PlaylistEntry().DurationText);
    }
}
