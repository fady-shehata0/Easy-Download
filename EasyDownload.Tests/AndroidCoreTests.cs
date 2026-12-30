using System.Net;
using System.Text;
using EasyDownload.Mobile.Core;
using Xunit;

namespace EasyDownload.Tests;

public sealed class AndroidCoreTests
{
    [Theory]
    [InlineData("v2.3.0", 2_003_000)]
    [InlineData("2.10.1-rc1", 2_010_001)]
    [InlineData("3.0", 3_000_000)]
    public void Version_code_grows_with_the_version(string version, int expected)
    {
        Assert.True(ReleaseVersion.TryParse(version, out var code));
        Assert.Equal(expected, code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("latest")]
    [InlineData("2.1000.0")]
    public void Invalid_versions_are_rejected(string version) =>
        Assert.False(ReleaseVersion.TryParse(version, out _));

    [Fact]
    public void Tag_and_apk_name_come_from_the_release_redirect()
    {
        var location = new Uri("https://github.com/fady-shehata0/Easy-Download/releases/tag/v2.4.0");
        Assert.Equal("v2.4.0", ReleaseVersion.TagFromLocation(location));
        Assert.Null(ReleaseVersion.TagFromLocation(new Uri("https://github.com/login")));
        Assert.Equal("x86_64", ReleaseVersion.Abi("x86_64"));
        Assert.Equal(
            "EasyDownload-Android-2.4.0-arm64-v8a.apk",
            ReleaseVersion.ApkName("2.4.0", ReleaseVersion.Abi("arm64-v8a")));
    }

    [Fact]
    public async Task Update_check_uses_the_redirect_without_calling_the_api()
    {
        var web = new FakeHandler(request => request.Method == HttpMethod.Head
            ? new HttpResponseMessage(HttpStatusCode.Found)
            : Redirect("v2.4.0"));
        var api = new FakeHandler(_ => throw new InvalidOperationException("The API must not be called."));

        var update = await Check(web, api, currentCode: 2_003_000);

        Assert.Equal("2.4.0", update?.Version);
        Assert.EndsWith("/v2.4.0/EasyDownload-Android-2.4.0-arm64-v8a.apk", update?.DownloadUrl);
        Assert.Null(await Check(web, api, currentCode: 2_004_000));
    }

    [Fact]
    public async Task Update_check_falls_back_to_the_api_and_never_offers_another_processor()
    {
        var web = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        var api = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"tag_name":"v2.4.0","assets":[{"name":"app-x86_64.apk","browser_download_url":"https://e/x"}]}""")
        });

        Assert.Null(await Check(web, api, currentCode: 1));
    }

    [Fact]
    public async Task Update_check_reports_failure_instead_of_up_to_date()
    {
        var offline = new FakeHandler(_ => throw new HttpRequestException("offline"));
        await Assert.ThrowsAsync<HttpRequestException>(() => Check(offline, offline, currentCode: 1));
    }

    [Fact]
    public void Arabic_names_survive_and_only_invalid_characters_change()
    {
        Assert.Equal("درس_ الأول.mp4", FileNames.Sanitize("درس: الأول.mp4"));
        Assert.Equal("download", FileNames.Sanitize(" .. "));
    }

    [Fact]
    public void Long_names_are_cut_by_bytes_and_keep_the_extension()
    {
        var name = FileNames.Sanitize(new string('ع', 300) + ".mp4");

        Assert.EndsWith(".mp4", name);
        Assert.InRange(Encoding.UTF8.GetByteCount(name), FileNames.MaxBytes - 1, FileNames.MaxBytes);
    }

    [Theory]
    [InlineData("720", "height<=720", false)]
    [InlineData("360", "height<=360", false)]
    [InlineData("mp3", "ba/b", true)]
    [InlineData("audio", "ba[ext=m4a]", false)]
    [InlineData("unknown", "bv*[ext=mp4]", false)]
    public void Quality_key_selects_the_matching_streams(string key, string expected, bool converts)
    {
        Assert.Contains(expected, MediaFormats.Selector(key));
        Assert.Equal(converts, MediaFormats.ConvertsAudio(key));
    }

    [Theory]
    [InlineData("ERROR: [youtube] x: Sign in to confirm you're not a bot.", DownloadErrorKind.BotCheck)]
    [InlineData("ERROR: [vimeo] 1: This video only works when logged-in.", DownloadErrorKind.LoginRequired)]
    [InlineData("ERROR: [youtube] x: Private video. Sign in if you've been granted access", DownloadErrorKind.Private)]
    [InlineData("ERROR: Requested format is not available.", DownloadErrorKind.FormatUnavailable)]
    [InlineData("ERROR: Unable to download webpage: HTTP Error 404: Not Found", DownloadErrorKind.NotFound)]
    [InlineData("WARNING: ffmpeg not found\nERROR: Unsupported URL: https://e", DownloadErrorKind.Unsupported)]
    [InlineData("ERROR: unable to write data: [Errno 28] No space left on device", DownloadErrorKind.NoSpace)]
    [InlineData("ERROR: The uploader has not made this video available in your country", DownloadErrorKind.GeoBlocked)]
    [InlineData("ERROR: robot.txt says something odd", DownloadErrorKind.Engine)]
    public void Engine_output_is_classified_by_its_error_line(string output, DownloadErrorKind expected) =>
        Assert.Equal(expected, ErrorMessages.ClassifyEngine(output));

    [Fact]
    public void Exceptions_are_classified_by_cause()
    {
        Assert.Equal(DownloadErrorKind.NotFound, ErrorMessages.Classify(
            new HttpRequestException("x", null, HttpStatusCode.NotFound)));
        Assert.Equal(DownloadErrorKind.InsecureLink, ErrorMessages.Classify(
            new HttpRequestException("Connection failure", new IOException("Cleartext HTTP traffic not permitted"))));
        Assert.Equal(DownloadErrorKind.NoSpace, ErrorMessages.Classify(new IOException("write failed: ENOSPC")));
        Assert.Equal(DownloadErrorKind.Permission, ErrorMessages.Classify(new UnauthorizedAccessException()));
        Assert.Equal(DownloadErrorKind.Storage, ErrorMessages.Classify(new IOException("disk")));
    }

    [Fact]
    public void Messages_are_localized_and_never_show_raw_text()
    {
        const string raw = "System.InvalidOperationException: secret internal detail";

        var arabic = ErrorMessages.Describe(new InvalidOperationException(raw), arabic: true);
        var english = ErrorMessages.Describe(new InvalidOperationException(raw), arabic: false);

        Assert.DoesNotContain("secret", arabic + english);
        Assert.Contains("استئناف", arabic);
        Assert.Contains("Resume", english);
        Assert.DoesNotContain("secret", ErrorMessages.Sanitize("ERROR: secret", arabic: true));
        foreach (var kind in Enum.GetValues<DownloadErrorKind>())
            Assert.NotEqual(ErrorMessages.Describe(kind, true), ErrorMessages.Describe(kind, false));
    }

    private static Task<AppUpdateInfo?> Check(FakeHandler web, FakeHandler api, long currentCode) =>
        new ReleaseChecker(new HttpClient(web), new HttpClient(api))
            .CheckAsync(currentCode, "arm64-v8a", _ => { }, CancellationToken.None);

    private static HttpResponseMessage Redirect(string tag)
    {
        var response = new HttpResponseMessage(HttpStatusCode.Found);
        response.Headers.Location = new Uri($"https://github.com/{ReleaseChecker.Repository}/releases/tag/{tag}");
        return response;
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(respond(request));
    }
}
