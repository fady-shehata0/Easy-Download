using System.Text.Json.Serialization;
using Android.Content;
using Android.OS;

namespace EasyDownload.Mobile.Services;

public sealed record AppUpdateInfo(string Version, long VersionCode, string DownloadUrl);

public sealed class AppUpdateService
{
    private const string LatestReleaseApi =
        "https://api.github.com/repos/fady-shehata0/Easy-Download/releases/latest";
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(20)
    };

    public async Task<AppUpdateInfo?> CheckAsync(Context context, CancellationToken ct)
    {
        var currentCode = AppVersion.Code(context);
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApi);
        request.Headers.UserAgent.ParseAdd($"EasyDownload/{AppVersion.Name(context)}");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");

        using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            return null;
        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var release = await System.Text.Json.JsonSerializer.DeserializeAsync(
            stream,
            UpdateJsonContext.Default.GitHubRelease,
            ct).ConfigureAwait(false);
        if (release is null || string.IsNullOrWhiteSpace(release.TagName))
            return null;

        int releaseCode;
        try
        {
            releaseCode = AppVersion.FromName(release.TagName);
        }
        catch (FormatException)
        {
            return null;
        }

        if (releaseCode <= currentCode)
            return null;

        var preferredAbi = Build.SupportedAbis?.FirstOrDefault() ?? "arm64-v8a";
        var abiName = preferredAbi.Contains("x86", StringComparison.OrdinalIgnoreCase)
            ? "x86_64"
            : "arm64-v8a";
        var apk = release.Assets.FirstOrDefault(asset =>
                     asset.Name.Contains(abiName, StringComparison.OrdinalIgnoreCase) &&
                     asset.Name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
                 ?? release.Assets.FirstOrDefault(asset =>
                     asset.Name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase));
        return apk is null
            ? null
            : new AppUpdateInfo(release.TagName.TrimStart('v'), releaseCode, apk.BrowserDownloadUrl);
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
internal sealed partial class UpdateJsonContext : JsonSerializerContext;
