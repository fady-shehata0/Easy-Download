using EasyDownload.Services;
using Xunit;

namespace EasyDownload.Tests;

public sealed class DownloadServiceTests
{
    private const string Url = "https://example.test/video";
    private const string Folder = @"C:\Downloads";
    private const string Ffmpeg = @"C:\Tools\ffmpeg.exe";

    [Theory]
    [InlineData("best", "bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/bv*+ba/b")]
    [InlineData("1080", "bv*[height<=1080][ext=mp4]+ba[ext=m4a]/bv*[height<=1080]+ba/b[height<=1080]/b[height<=1080]/b")]
    [InlineData("720", "bv*[height<=720][ext=mp4]+ba[ext=m4a]/bv*[height<=720]+ba/b[height<=720]/b[height<=720]/b")]
    [InlineData("480", "bv*[height<=480][ext=mp4]+ba[ext=m4a]/bv*[height<=480]+ba/b[height<=480]/b[height<=480]/b")]
    [InlineData("360", "bv*[height<=360][ext=mp4]+ba[ext=m4a]/bv*[height<=360]+ba/b[height<=360]/b[height<=360]/b")]
    public void BuildYtDlpArguments_Mp4Formats_ContainsExpectedFormat(string format, string expected)
    {
        var args = DownloadService.BuildYtDlpArguments(format, Ffmpeg, Url, Folder, "missing");
        Assert.Contains("--format", args);
        Assert.Contains(expected, args);
        Assert.Contains("--merge-output-format", args);
        Assert.Contains("mp4", args);
    }

    [Theory]
    [InlineData("mp3", "mp3", true)]
    [InlineData("m4a", "m4a", false)]
    [InlineData("wav", "wav", false)]
    public void BuildYtDlpArguments_AudioFormats_ContainsExpectedFormat(string format, string expected, bool qualityZero)
    {
        var args = DownloadService.BuildYtDlpArguments(format, Ffmpeg, Url, Folder, "missing");
        Assert.Contains("--extract-audio", args);
        Assert.Contains("--audio-format", args);
        Assert.Contains(expected, args);
        Assert.Equal(qualityZero, args.Contains("0"));
    }

    [Fact]
    public void BuildYtDlpArguments_OriginalAudio_ContainsBestAudioFormat()
    {
        var args = DownloadService.BuildYtDlpArguments("audio", Ffmpeg, Url, Folder, "missing");
        Assert.Contains("ba[ext=m4a]/ba/b", args);
    }

    [Fact]
    public void BuildYtDlpArguments_SelectedPlaylistItems_UsesYesPlaylistAndItems()
    {
        var args = DownloadService.BuildYtDlpArguments("best", Ffmpeg, Url, Folder, "missing", "3,5", true);
        Assert.Contains("--yes-playlist", args);
        Assert.Contains("--playlist-items", args);
        Assert.Contains("3,5", args);
        Assert.DoesNotContain("--no-playlist", args);
    }

    [Fact]
    public void ParsePlaylistMetadata_TenVideoPlaylist_ReturnsTenEntries()
    {
        var entries = string.Join(",", Enumerable.Range(1, 10).Select(i => $"{{\"id\":\"{i}\",\"title\":\"Video {i}\",\"duration\":60}}"));
        var json = $"{{\"_type\":\"playlist\",\"playlist_title\":\"Test playlist\",\"entries\":[{entries}]}}";
        var metadata = DownloadService.ParsePlaylistMetadata(json);
        Assert.NotNull(metadata);
        Assert.True(metadata.IsPlaylist);
        Assert.Equal(10, metadata.VideoCount);
        Assert.Equal("Video 3", metadata.Entries[2].Name);
    }

    [Theory]
    [InlineData("ERROR: This video has been removed", "ErrorVideoDeleted")]
    [InlineData("ERROR: This video is private", "ErrorPrivate")]
    [InlineData("ERROR: This video is not available in your country", "ErrorGeoBlocked")]
    [InlineData("ERROR: Sign in to confirm your age", "ErrorLoginRequired")]
    [InlineData("ERROR: Unsupported URL", "ErrorBadUrl")]
    [InlineData("ERROR: HTTP Error 401", "ErrorAccessDenied")]
    [InlineData("ERROR: HTTP Error 403", "ErrorAccessDenied")]
    [InlineData("ERROR: Connection reset by peer", "ErrorNetwork")]
    [InlineData("ERROR: HTTP Error 500", "ErrorNetwork")]
    [InlineData("ERROR: HTTP Error 429", "ErrorRateLimited")]
    [InlineData("ERROR: No space left on device", "ErrorDiskFull")]
    [InlineData("ERROR: ffmpeg not found", "ErrorFfmpegMissing")]
    [InlineData("ERROR: Requested format is not available", "ErrorFormatUnavailable")]
    public void ErrorTranslator_KnownCases_ReturnsLocalizedKey(string raw, string expectedKey)
    {
        var localization = AppLocalization.Instance;
        var oldLanguage = localization.Language;
        try
        {
            localization.Language = AppLanguage.English;
            Assert.Equal(localization[expectedKey], ErrorTranslator.Translate(raw, localization));
        }
        finally
        {
            localization.Language = oldLanguage;
        }
    }

    [Theory]
    [InlineData("ERROR: Unable to extract webpage: HTTP Error 403: Forbidden", "ErrorAccessDenied")]
    [InlineData("ERROR: Forbidden", "ErrorGeneric")]
    [InlineData("ERROR: Access denied", "ErrorGeneric")]
    [InlineData("ERROR: Unauthorized", "ErrorGeneric")]
    [InlineData("ERROR: HTTP Error 403: Forbidden", "ErrorAccessDenied")]
    public void ErrorTranslator_AccessDeniedCases_ReturnsExpectedKey(string raw, string expectedKey)
    {
        var localization = AppLocalization.Instance;
        var oldLanguage = localization.Language;
        try
        {
            localization.Language = AppLanguage.English;
            Assert.Equal(localization[expectedKey], ErrorTranslator.Translate(raw, localization));
        }
        finally { localization.Language = oldLanguage; }
    }
}
