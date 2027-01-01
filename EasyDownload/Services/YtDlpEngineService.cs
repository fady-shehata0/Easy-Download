using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace EasyDownload.Services;

public sealed class YtDlpReleaseInfo
{
    public string Version { get; init; } = "";
    public string EngineUrl { get; init; } = "";
    public string ChecksumUrl { get; init; } = "";
}

public sealed class YtDlpEngineUpdateResult
{
    public string TargetPath { get; init; } = "";
    public string Version { get; init; } = "";
}

public sealed class YtDlpHashMismatchException(string actual, string expected) : Exception
{
    public string Actual { get; } = actual;
    public string Expected { get; } = expected;
}

public sealed class YtDlpChecksumMissingException : Exception;
public sealed class YtDlpBackupCorruptException : Exception;

/// <summary>Updates the bundled yt-dlp.exe from the official yt-dlp GitHub release.</summary>
public sealed class YtDlpEngineService
{
    private const string LatestReleaseApi = "https://api.github.com/repos/yt-dlp/yt-dlp/releases/latest";
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("EasyDownload/" + AppInfo.Version + " (Windows)");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static string GetTargetPath()
        => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "EasyDownload", "tools", "yt-dlp.exe");

    public static string GetBackupPath(string targetPath) => targetPath + ".previous";
    public static string GetBackupHashPath(string targetPath) => targetPath + ".previous.sha256";

    public async Task<YtDlpReleaseInfo> FetchLatestAsync(CancellationToken ct = default)
    {
        using var response = await Http.GetAsync(LatestReleaseApi, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var version = GetString(root, "tag_name");
        string? engineUrl = null;
        string? checksumUrl = null;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = GetString(asset, "name");
                var url = GetString(asset, "browser_download_url");
                if (name.Equals("yt-dlp.exe", StringComparison.OrdinalIgnoreCase)) engineUrl = url;
                if (name.Equals("SHA2-256SUMS", StringComparison.OrdinalIgnoreCase)) checksumUrl = url;
            }
        }
        if (string.IsNullOrWhiteSpace(engineUrl) || string.IsNullOrWhiteSpace(checksumUrl))
            throw new YtDlpChecksumMissingException();
        if (!UpdateService.IsTrustedDownloadUrl(engineUrl) || !UpdateService.IsTrustedDownloadUrl(checksumUrl))
            throw new InvalidOperationException("Untrusted yt-dlp release URL.");
        return new YtDlpReleaseInfo
        {
            Version = version,
            EngineUrl = engineUrl,
            ChecksumUrl = checksumUrl
        };
    }

    public async Task<YtDlpEngineUpdateResult> UpdateLatestAsync(
        IProgress<(long Received, long? Total)>? progress,
        CancellationToken ct = default)
    {
        var release = await FetchLatestAsync(ct).ConfigureAwait(false);
        var target = GetTargetPath();
        var newPath = target + ".new";
        var checksumPath = target + ".sha256";
        try
        {
            await new UpdateService().DownloadFileAsync(release.EngineUrl, newPath, progress, ct).ConfigureAwait(false);
            await new UpdateService().DownloadFileAsync(release.ChecksumUrl, checksumPath, null, ct).ConfigureAwait(false);
            var checksumText = await File.ReadAllTextAsync(checksumPath, ct).ConfigureAwait(false);
            var expected = UpdateService.ParseExpectedSha256(checksumText, "yt-dlp.exe");
            if (string.IsNullOrWhiteSpace(expected))
                throw new YtDlpChecksumMissingException();
            var actual = UpdateService.ComputeSha256(newPath);
            if (!UpdateService.VerifySha256(newPath, expected))
                throw new YtDlpHashMismatchException(actual, expected);

            var backup = GetBackupPath(target);
            if (File.Exists(target))
            {
                File.Copy(target, backup, overwrite: true);
                await File.WriteAllTextAsync(GetBackupHashPath(target), UpdateService.ComputeSha256(backup), ct).ConfigureAwait(false);
            }
            if (File.Exists(target))
                File.Replace(newPath, target, destinationBackupFileName: null);
            else
                File.Move(newPath, target);
            File.SetLastWriteTimeUtc(target, DateTime.UtcNow);
            SaveLastUpdateDate(DateTime.UtcNow);
            return new YtDlpEngineUpdateResult { TargetPath = target, Version = release.Version };
        }
        finally
        {
            try { if (File.Exists(newPath)) File.Delete(newPath); } catch { }
            try { if (File.Exists(checksumPath)) File.Delete(checksumPath); } catch { }
        }
    }

    public async Task RestorePreviousAsync(CancellationToken ct = default)
    {
        var target = GetTargetPath();
        var backup = GetBackupPath(target);
        if (!File.Exists(backup))
            throw new FileNotFoundException();
        var hashPath = GetBackupHashPath(target);
        if (!File.Exists(hashPath) || !UpdateService.VerifySha256(backup, await File.ReadAllTextAsync(hashPath, ct).ConfigureAwait(false)))
            throw new YtDlpBackupCorruptException();
        var restorePath = target + ".restore";
        try
        {
            await Task.Run(() => File.Copy(backup, restorePath, overwrite: true), ct).ConfigureAwait(false);
            await ReplaceWithRetryAsync(restorePath, target, ct).ConfigureAwait(false);
            File.SetLastWriteTimeUtc(target, DateTime.UtcNow);
            SaveLastUpdateDate(DateTime.UtcNow);
        }
        finally
        {
            try { if (File.Exists(restorePath)) File.Delete(restorePath); } catch { }
        }
    }

    private static async Task ReplaceWithRetryAsync(string source, string target, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (File.Exists(target))
                    File.Replace(source, target, destinationBackupFileName: null);
                else
                    File.Move(source, target);
                return;
            }
            catch (IOException) when (attempt < 3)
            {
                await Task.Delay(500, ct).ConfigureAwait(false);
            }
        }
    }

    public static async Task<string> GetCurrentVersionAsync(string targetPath, CancellationToken ct = default)
    {
        if (!File.Exists(targetPath)) return "";
        var start = new ProcessStartInfo(targetPath, "--version")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using var process = new Process { StartInfo = start };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        using var reg = timeout.Token.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
        });
        try
        {
            if (!process.Start()) return "";
            var outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            var output = (await outputTask.ConfigureAwait(false)).Trim();
            await errorTask.ConfigureAwait(false);
            return process.ExitCode == 0 ? output : "";
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return "";
        }
    }

    public static DateTime? GetLastUpdateDate(string targetPath)
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "EasyDownload", "engine-update.json");
        try
        {
            if (File.Exists(path))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.TryGetProperty("lastUpdateUtc", out var value)
                    && value.ValueKind == JsonValueKind.String
                    && DateTime.TryParse(value.GetString(), out var date))
                    return date.ToUniversalTime();
            }
        }
        catch { }
        try { return File.Exists(targetPath) ? File.GetLastWriteTimeUtc(targetPath) : null; }
        catch { return null; }
    }

    private static void SaveLastUpdateDate(DateTime date)
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "EasyDownload");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "engine-update.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new { lastUpdateUtc = date.ToUniversalTime() }));
    }

    private static string GetString(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";
}
