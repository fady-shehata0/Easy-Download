using EasyDownload.Models;
using EasyDownload.Services;
using Xunit;

namespace EasyDownload.Tests;

public sealed class GeneralDownloaderTests
{
    [Theory]
    [InlineData("archive.zip", null, FileCategory.Archive)]
    [InlineData("backup.tar.gz", null, FileCategory.Archive)]
    [InlineData("bundle.7z", null, FileCategory.Archive)]
    [InlineData("disk.iso", null, FileCategory.Archive)]
    [InlineData("photo.png", null, FileCategory.Image)]
    [InlineData("banner.webp", null, FileCategory.Image)]
    [InlineData("vector.svg", null, FileCategory.Image)]
    [InlineData("report.pdf", null, FileCategory.Document)]
    [InlineData("sheet.xlsx", null, FileCategory.Document)]
    [InlineData("notes.md", null, FileCategory.Document)]
    [InlineData("setup.exe", null, FileCategory.Program)]
    [InlineData("installer.msi", null, FileCategory.Program)]
    [InlineData("app.apk", null, FileCategory.Program)]
    [InlineData("movie.mkv", null, FileCategory.Video)]
    [InlineData("track.flac", null, FileCategory.Audio)]
    [InlineData("unknown_file", "application/zip", FileCategory.Archive)]
    [InlineData("unknown_file", "image/jpeg", FileCategory.Image)]
    [InlineData("unknown_file", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", FileCategory.Document)]
    [InlineData("unknown_file", "application/x-msdownload", FileCategory.Program)]
    [InlineData("unknown_file", "application/octet-stream", FileCategory.Other)]
    [InlineData("webpage", "text/html", FileCategory.Other)]
    public void FileCategorizer_Categorize_MapsExtensionsAndMime(string fileName, string? mime, FileCategory expected)
        => Assert.Equal(expected, FileCategorizer.Categorize(fileName, mime));

    [Theory]
    [InlineData("best", FileCategory.Video)]
    [InlineData("1080", FileCategory.Video)]
    [InlineData("720", FileCategory.Video)]
    [InlineData("mp3", FileCategory.Audio)]
    [InlineData("m4a", FileCategory.Audio)]
    [InlineData("wav", FileCategory.Audio)]
    [InlineData("audio", FileCategory.Audio)]
    public void FileCategorizer_CategoryFromMediaFormat_MatchesOutputType(string format, FileCategory expected)
        => Assert.Equal(expected, FileCategorizer.CategoryFromMediaFormat(format));

    [Fact]
    public void FileCategorizer_EnsureTargetFolder_CreatesThenReusesExistingFolder()
    {
        var baseDir = Path.Combine(Path.GetTempPath(), "EasyDownloadTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var createdPath = FileCategorizer.EnsureTargetFolder(baseDir, FileCategory.Archive, AppLanguage.English, autoOrganize: true, out var createdFirst);
            Assert.True(createdFirst);
            Assert.True(Directory.Exists(createdPath));
            Assert.Equal(Path.Combine(baseDir, "Archives"), createdPath);

            var reusedPath = FileCategorizer.EnsureTargetFolder(baseDir, FileCategory.Archive, AppLanguage.English, autoOrganize: true, out var createdSecond);
            Assert.False(createdSecond);
            Assert.Equal(createdPath, reusedPath);

            var flatPath = FileCategorizer.EnsureTargetFolder(baseDir, FileCategory.Image, AppLanguage.English, autoOrganize: false, out _);
            Assert.Equal(baseDir, flatPath);
        }
        finally
        {
            if (Directory.Exists(baseDir))
                Directory.Delete(baseDir, recursive: true);
        }
    }

    [Fact]
    public void FileCategorizer_EnsureTargetFolder_UsesArabicNamesInArabicMode()
    {
        var baseDir = Path.Combine(Path.GetTempPath(), "EasyDownloadTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = FileCategorizer.EnsureTargetFolder(baseDir, FileCategory.Archive, AppLanguage.Arabic, autoOrganize: true, out var created);
            Assert.True(created);
            Assert.Equal(Path.Combine(baseDir, "ملفات مضغوطة"), path);
        }
        finally
        {
            if (Directory.Exists(baseDir))
                Directory.Delete(baseDir, recursive: true);
        }
    }

    [Theory]
    [InlineData("application/x-rar-compressed", ".rar")]
    [InlineData("application/x-7z-compressed", ".7z")]
    [InlineData("image/webp", ".webp")]
    [InlineData("application/vnd.android.package-archive", ".apk")]
    [InlineData("application/vnd.openxmlformats-officedocument.wordprocessingml.document", ".docx")]
    [InlineData("application/x-msdownload", ".exe")]
    public void FileNaming_ExtensionFromMime_SupportsGeneralFiles(string mime, string expected)
        => Assert.Equal(expected, FileNaming.ExtensionFromMime(mime));

    [Fact]
    public void DownloadService_ParseMediaInspection_ExtractsHeightsAndMetadata()
    {
        const string json = """
        {
            "title": "Sample Video",
            "ext": "mp4",
            "duration": 125,
            "filesize_approx": 10485760,
            "formats": [
                { "vcodec": "avc1", "acodec": "none", "height": 1080 },
                { "vcodec": "avc1", "acodec": "none", "height": 720 },
                { "vcodec": "none", "acodec": "mp4a" }
            ]
        }
        """;
        var result = DownloadService.ParseMediaInspection(new Uri("https://youtube.com/watch?v=abc"), json);
        Assert.True(result.IsMedia);
        Assert.Equal("Sample Video", result.DisplayName);
        Assert.Equal(125, result.DurationSeconds);
        Assert.Equal(10485760, result.FileSizeBytes);
        Assert.Equal(FileCategory.Video, result.Category);
        Assert.Equal([1080, 720], result.AvailableVideoHeights);
    }

    [Fact]
    public void DownloadService_ParseMediaInspection_DetectsAudioOnly()
    {
        const string json = """
        {
            "title": "Podcast Episode",
            "ext": "m4a",
            "duration": 300,
            "formats": [
                { "vcodec": "none", "acodec": "mp4a" }
            ]
        }
        """;
        var result = DownloadService.ParseMediaInspection(new Uri("https://example.com/audio"), json);
        Assert.Equal(FileCategory.Audio, result.Category);
    }

    [Fact]
    public void ErrorLogService_PersistsExportsAndClearsEntries()
    {
        var logDir = Path.Combine(Path.GetTempPath(), "EasyDownloadLogs_" + Guid.NewGuid().ToString("N"));
        try
        {
            var service = new ErrorLogService(logDir);
            service.LogError("Download", "archive.zip", "Connection dropped", "HTTP 503", "https://example.com/archive.zip");
            service.LogWarning("Verify", "example.com", "No Content-Length header", "", "https://example.com/file");

            Assert.Equal(2, service.TotalCount);
            Assert.Equal(1, service.ErrorCount);

            // Reload from disk with a fresh instance.
            var reloaded = new ErrorLogService(logDir);
            var entries = reloaded.GetEntries();
            Assert.Equal(2, entries.Count);
            Assert.Contains(entries, e => e.Level == ErrorLogLevel.Error && e.Title == "archive.zip");

            // Export text report.
            var exportPath = Path.Combine(logDir, "export.txt");
            reloaded.ExportText(exportPath);
            var exported = File.ReadAllText(exportPath);
            Assert.Contains("archive.zip", exported);
            Assert.Contains("HTTP 503", exported);

            // Daily .log file should also exist.
            Assert.NotEmpty(Directory.EnumerateFiles(logDir, "easy-download-*.log"));

            // Clear entries.
            reloaded.Clear();
            Assert.Equal(0, reloaded.TotalCount);
            Assert.Equal(0, new ErrorLogService(logDir).TotalCount);
        }
        finally
        {
            if (Directory.Exists(logDir))
                Directory.Delete(logDir, recursive: true);
        }
    }

    [Fact]
    public void QueuePersistence_RoundTripsCategoryAndDirectFileMetadata()
    {
        var path = Path.GetTempFileName();
        try
        {
            var jobs = new[]
            {
                new DownloadJob
                {
                    Url = "https://example.com/a.zip",
                    Name = "my-backup.zip",
                    State = JobState.Paused,
                    Category = FileCategory.Archive,
                    CustomFileName = "my-backup.zip",
                    IsDirectFile = true
                }
            };
            QueuePersistence.Save(path, jobs);
            var loaded = QueuePersistence.Load(path);
            Assert.Single(loaded);
            Assert.Equal(FileCategory.Archive, loaded[0].Category);
            Assert.Equal("my-backup.zip", loaded[0].CustomFileName);
            Assert.True(loaded[0].IsDirectFile);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(100, 100, true)]
    [InlineData(40, 100, false)]
    [InlineData(0, 0, false)]
    [InlineData(100, 0, true)]
    public void DownloadService_IsTransferComplete_RejectsShortFiles(long written, long expected, bool complete)
        => Assert.Equal(complete, DownloadService.IsTransferComplete(written, expected));

    [Theory]
    [InlineData("text/html", "file.zip", true)]
    [InlineData("text/html", "page.html", false)]
    [InlineData("application/zip", "file.zip", false)]
    [InlineData("application/xhtml+xml", "readme.txt", true)]
    [InlineData("text/plain", "readme.txt", false)]
    public void DownloadService_LooksLikeWebPage_FlagsHtmlUnderFileExtension(string mime, string fileName, bool expected)
        => Assert.Equal(expected, DownloadService.LooksLikeWebPage(mime, fileName));

    [Fact]
    public void DownloadService_HasProducedFile_RequiresExistingNonEmptyFile()
    {
        var folder = Path.Combine(Path.GetTempPath(), "EasyDownloadProduced_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var missing = Path.Combine(folder, "missing.bin");
            Assert.False(DownloadService.HasProducedFile(missing, out var missingLength));
            Assert.Equal(0, missingLength);

            var empty = Path.Combine(folder, "empty.bin");
            File.WriteAllBytes(empty, []);
            Assert.False(DownloadService.HasProducedFile(empty, out var emptyLength));
            Assert.Equal(0, emptyLength);

            var real = Path.Combine(folder, "real.bin");
            File.WriteAllBytes(real, [1, 2, 3]);
            Assert.True(DownloadService.HasProducedFile(real, out var realLength));
            Assert.Equal(3, realLength);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData(1000L, 1000L, true)]
    [InlineData(1000L, 0L, false)]
    [InlineData(1000L, 500L, false)]
    [InlineData(1000L, null, true)]
    public void DownloadService_RangeStartsAt_OnlyAppendsAtTheSameOffset(long existing, long? rangeFrom, bool expected)
        => Assert.Equal(expected, DownloadService.RangeStartsAt(existing, rangeFrom));

    [Theory]
    [InlineData(null, "anything", true)]
    [InlineData("\"abc\"", "\"abc\"", true)]
    [InlineData("\"abc\"", "\"def\"", false)]
    [InlineData("\"abc\"", null, true)]
    public void DownloadService_ValidatorMatches_OnlyRejectsARealChange(string? expected, string? actual, bool matches)
        => Assert.Equal(matches, DownloadService.ValidatorMatches(expected, actual));

    [Fact]
    public void QueuePersistence_RoundTripsExpectedBytes()
    {
        var path = Path.GetTempFileName();
        try
        {
            var jobs = new[]
            {
                new DownloadJob
                {
                    Url = "https://example.com/a.zip",
                    State = JobState.Paused,
                    ExpectedBytes = 123456789
                }
            };
            QueuePersistence.Save(path, jobs);
            var loaded = QueuePersistence.Load(path);
            Assert.Single(loaded);
            Assert.Equal(123456789, loaded[0].ExpectedBytes);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
