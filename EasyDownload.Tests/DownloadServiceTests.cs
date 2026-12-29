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

    [Theory]
    [InlineData("ERROR: This video has been removed", "ErrorVideoDeleted")]
    [InlineData("ERROR: This video is private", "ErrorPrivate")]
    [InlineData("ERROR: This video is not available in your country", "ErrorGeoBlocked")]
    [InlineData("ERROR: Sign in to confirm your age", "ErrorLoginRequired")]
    [InlineData("ERROR: Unsupported URL", "ErrorBadUrl")]
    [InlineData("ERROR: Connection reset by peer", "ErrorNetwork")]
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
}
