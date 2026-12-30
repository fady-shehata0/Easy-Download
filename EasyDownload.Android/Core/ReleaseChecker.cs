using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EasyDownload.Mobile.Core;

public sealed record AppUpdateInfo(string Version, long VersionCode, string DownloadUrl);

/// <param name="noRedirect">A client that must not follow redirects.</param>
public sealed class ReleaseChecker(HttpClient noRedirect, HttpClient api)
{
    public const string Repository = "fady-shehata0/Easy-Download";
    public const string LatestPage = "https://github.com/" + Repository + "/releases/latest";
    public const string LatestApi = "https://api.github.com/repos/" + Repository + "/releases/latest";

    /// <summary>Returns null when no newer APK exists; throws when neither source answers.</summary>
    public async Task<AppUpdateInfo?> CheckAsync(long currentCode, string abi, Action<string> log, CancellationToken ct)
    {
        // The web redirect needs no token and is not subject to the API rate limit.
        try
        {
            using var response = await noRedirect
                .GetAsync(LatestPage, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);
            var tag = ReleaseVersion.TagFromLocation(response.Headers.Location);
            if (tag is not null && ReleaseVersion.TryParse(tag, out var code))
            {
                log($"Latest release from redirect: {tag}");
                if (code <= currentCode) return null;

                var version = tag.TrimStart('v');
                var url = $"https://github.com/{Repository}/releases/download/{tag}/{ReleaseVersion.ApkName(version, abi)}";
                using var head = new HttpRequestMessage(HttpMethod.Head, url);
                using var asset = await noRedirect.SendAsync(head, ct).ConfigureAwait(false);
                if (asset.StatusCode is HttpStatusCode.OK or HttpStatusCode.Found)
                    return new AppUpdateInfo(version, code, url);
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log($"Redirect check failed: {ex}");
        }

        log("Falling back to the GitHub API.");
        return await CheckApiAsync(currentCode, abi, ct).ConfigureAwait(false);
    }

    private async Task<AppUpdateInfo?> CheckApiAsync(long currentCode, string abi, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestApi);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await api.SendAsync(request, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var release = JsonSerializer.Deserialize(
            await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false),
            ReleaseJsonContext.Default.GitHubRelease);
        if (release is null || !ReleaseVersion.TryParse(release.TagName, out var code))
            throw new HttpRequestException("Unexpected release response.");
        if (code <= currentCode) return null;

        var apks = release.Assets
            .Where(asset => asset.Name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
            .ToList();
        // Never offer an APK built for another processor.
        var match = apks.FirstOrDefault(asset => asset.Name.Contains(abi, StringComparison.OrdinalIgnoreCase))
            ?? apks.FirstOrDefault(asset =>
                !asset.Name.Contains("arm64", StringComparison.OrdinalIgnoreCase) &&
                !asset.Name.Contains("x86", StringComparison.OrdinalIgnoreCase));
        return match is null
            ? null
            : new AppUpdateInfo(release.TagName.TrimStart('v'), code, match.BrowserDownloadUrl);
    }
}

public sealed class GitHubRelease
{
    [JsonPropertyName("tag_name")]
    public string TagName { get; set; } = "";

    [JsonPropertyName("assets")]
    public List<GitHubAsset> Assets { get; set; } = [];
}

public sealed class GitHubAsset
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("browser_download_url")]
    public string BrowserDownloadUrl { get; set; } = "";
}

[JsonSerializable(typeof(GitHubRelease))]
internal sealed partial class ReleaseJsonContext : JsonSerializerContext;
