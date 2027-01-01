using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace EasyDownload.Services;

public sealed class UpdateInfo
{
    public bool UpdateAvailable { get; init; }
    public string CurrentVersion { get; init; } = AppInfo.Version;
    public string LatestVersion { get; init; } = "";
    public string ReleaseUrl { get; init; } = AppInfo.ReleasesUrl;
    public string ReleaseNotes { get; init; } = "";
    public string? InstallerDownloadUrl { get; init; }
    public string? ChecksumDownloadUrl { get; init; }
    public string? Error { get; init; }
    public string? ETag { get; init; }
    public bool NotModified { get; init; }
    public bool HasError => !string.IsNullOrWhiteSpace(Error);
}

/// <summary>Checks GitHub Releases for a newer version and downloads the installer.</summary>
public sealed class UpdateService
{
    private static readonly HttpClient Http = CreateClient();
    private static readonly HttpClient DownloadHttp = CreateDownloadClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("EasyDownload/" + AppInfo.Version + " (Windows)");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    private static HttpClient CreateDownloadClient()
    {
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("EasyDownload/" + AppInfo.Version + " (Windows)");
        return client;
    }

    public async Task<UpdateInfo> CheckAsync(CancellationToken ct = default, string? etag = null)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, AppInfo.LatestReleaseApi);
            if (!string.IsNullOrWhiteSpace(etag))
                request.Headers.TryAddWithoutValidation("If-None-Match", etag);
            using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotModified)
                return new UpdateInfo { CurrentVersion = AppInfo.Version, ReleaseUrl = AppInfo.ReleasesUrl, NotModified = true, ETag = etag };
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                // No published release yet, or the repository is not public yet.
                return new UpdateInfo
                {
                    CurrentVersion = AppInfo.Version,
                    ReleaseUrl = AppInfo.ReleasesUrl,
                    Error = "no-release"
                };
            }

            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == HttpStatusCode.Forbidden &&
                    response.Headers.TryGetValues("X-RateLimit-Remaining", out var values) &&
                    values.Any(value => value == "0"))
                    return new UpdateInfo { CurrentVersion = AppInfo.Version, ReleaseUrl = AppInfo.ReleasesUrl, Error = "rate-limit" };
                return new UpdateInfo
                {
                    CurrentVersion = AppInfo.Version,
                    ReleaseUrl = AppInfo.ReleasesUrl,
                    Error = $"HTTP {(int)response.StatusCode}"
                };
            }

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var tag = GetString(root, "tag_name");
            var latest = NormalizeVersion(tag);
            var releaseUrl = GetString(root, "html_url");
            if (string.IsNullOrWhiteSpace(releaseUrl)) releaseUrl = AppInfo.ReleasesUrl;
            if (!IsTrustedReleaseUrl(releaseUrl)) releaseUrl = AppInfo.ReleasesUrl;
            var notes = GetString(root, "body");

            string? installerUrl = null;
            string? checksumUrl = null;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = GetString(asset, "name");
                    var url = GetString(asset, "browser_download_url");
                    if (string.IsNullOrWhiteSpace(url)) continue;
                    if (name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                    {
                        if (IsTrustedDownloadUrl(url)) checksumUrl = url;
                        continue;
                    }
                }
                installerUrl = FindSetupAssetUrl(assets, latest);
                if (installerUrl != null && !IsTrustedDownloadUrl(installerUrl))
                    return new UpdateInfo
                    {
                        CurrentVersion = AppInfo.Version,
                        ReleaseUrl = releaseUrl,
                        Error = "untrusted-url"
                    };
            }

            var available = CompareVersions(latest, AppInfo.Version) > 0;
            if (available && string.IsNullOrWhiteSpace(installerUrl))
            {
                return new UpdateInfo
                {
                    UpdateAvailable = false,
                    CurrentVersion = AppInfo.Version,
                    LatestVersion = string.IsNullOrWhiteSpace(latest) ? tag : latest,
                    ReleaseUrl = releaseUrl,
                    ReleaseNotes = notes ?? "",
                    Error = "missing-setup"
                };
            }
            return new UpdateInfo
            {
                UpdateAvailable = available,
                CurrentVersion = AppInfo.Version,
                LatestVersion = string.IsNullOrWhiteSpace(latest) ? tag : latest,
                ReleaseUrl = releaseUrl,
                ReleaseNotes = notes ?? "",
                InstallerDownloadUrl = installerUrl,
                ChecksumDownloadUrl = checksumUrl,
                ETag = response.Headers.ETag?.Tag
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new UpdateInfo
            {
                CurrentVersion = AppInfo.Version,
                ReleaseUrl = AppInfo.ReleasesUrl,
                Error = ex.Message
            };
        }
    }

    public static bool IsTrustedDownloadUrl(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttps) return false;
        var host = uri.Host;
        return host.Equals("github.com", StringComparison.OrdinalIgnoreCase) ||
               host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase) ||
               host.Equals("githubusercontent.com", StringComparison.OrdinalIgnoreCase) ||
               host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsTrustedReleaseUrl(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        return uri.Scheme == Uri.UriSchemeHttps && uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase);
    }

    public async Task DownloadFileAsync(string url, string destinationPath, IProgress<(long Received, long? Total)>? progress, CancellationToken ct = default)
    {
        if (!IsTrustedDownloadUrl(url))
            throw new InvalidOperationException("Refusing to download update from an untrusted URL.");
        var directory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
        var tempPath = destinationPath + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            using var response = await DownloadHttp.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength;
            await using var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            await using var target = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            var buffer = new byte[81920];
            long received = 0;
            while (true)
            {
                using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
                idle.CancelAfter(TimeSpan.FromSeconds(60));
                int read;
                try
                {
                    read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), idle.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    throw new TimeoutException("The update download stalled.");
                }
                if (read <= 0) break;
                await target.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                received += read;
                progress?.Report((received, total));
            }

            if (total is long expectedLength && received != expectedLength)
                throw new IOException($"Update download incomplete: received {received} of {expectedLength} bytes.");
            await target.FlushAsync(ct).ConfigureAwait(false);
            await target.DisposeAsync().ConfigureAwait(false);
            File.Move(tempPath, destinationPath, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            throw;
        }
    }

    public static string ComputeSha256(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    public static bool VerifySha256(string filePath, string expectedHash)
    {
        if (string.IsNullOrWhiteSpace(expectedHash)) return false;
        var expected = expectedHash.Trim();
        if (expected.Length != 64) return false;
        return string.Equals(ComputeSha256(filePath), expected, StringComparison.OrdinalIgnoreCase);
    }

    public static string? ParseExpectedSha256(string checksumFileText, string installerFileName)
    {
        var wanted = Path.GetFileName((installerFileName ?? "").Trim());
        if (string.IsNullOrWhiteSpace(wanted)) return null;
        foreach (var line in checksumFileText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None))
        {
            var parts = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;
            var hash = parts[0].Trim();
            if (hash.Length != 64 || !hash.All(Uri.IsHexDigit)) continue;
            var name = string.Join(" ", parts.Skip(1)).Trim().TrimStart('*').Replace('\\', '/');
            var candidate = Path.GetFileName(name);
            if (string.Equals(candidate, wanted, StringComparison.OrdinalIgnoreCase))
                return hash;
        }
        return null;
    }

    public static string? FindSetupAssetUrl(JsonElement assets, string? latestVersion = null)
    {
        if (assets.ValueKind != JsonValueKind.Array) return null;
        var expected = string.IsNullOrWhiteSpace(latestVersion)
            ? null
            : $"EasyDownload-Setup-{latestVersion.Trim().TrimStart('v', 'V')}.exe";
        foreach (var asset in assets.EnumerateArray())
        {
            var name = GetString(asset, "name");
            var url = GetString(asset, "browser_download_url");
            if (string.IsNullOrWhiteSpace(url)) continue;
            var matches = expected != null
                ? string.Equals(name, expected, StringComparison.OrdinalIgnoreCase)
                : name.Contains("Setup", StringComparison.OrdinalIgnoreCase) &&
                  name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
            if (matches) return url;
        }
        return null;
    }

    private static string GetString(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    private static string NormalizeVersion(string tag)
    {
        var v = (tag ?? "").Trim();
        if (v.StartsWith("v", StringComparison.OrdinalIgnoreCase)) v = v[1..];
        var dash = v.IndexOfAny(new[] { '-', '+', ' ' });
        if (dash > 0) v = v[..dash];
        return v;
    }

    public static int CompareVersions(string? left, string? right)
    {
        var a = ParseVersion(left);
        var b = ParseVersion(right);
        if (a == null && b == null) return 0;
        if (a == null) return -1;
        if (b == null) return 1;
        return a.CompareTo(b);
    }

    private static Version? ParseVersion(string? value)
    {
        var text = NormalizeVersion(value ?? "");
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (!Version.TryParse(text, out var v)) return null;
        return new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));
    }
}
