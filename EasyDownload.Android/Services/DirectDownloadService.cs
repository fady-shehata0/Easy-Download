using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Android.Content;
using Android.OS;
using Android.Webkit;
using EasyDownload.Mobile.Models;

namespace EasyDownload.Mobile.Services;

public sealed class DirectDownloadService
{
    private readonly HttpClient _http;
    private readonly Context _context;
    private readonly AndroidFileStore _fileStore;

    public event Action<DownloadJob>? ProgressChanged;

    public DirectDownloadService(Context context)
    {
        _context = context.ApplicationContext ?? context;
        _fileStore = new AndroidFileStore(_context);
        _http = CreateClient(_context);
    }

    public async Task RunAsync(DownloadJob job, CancellationToken ct)
    {
        job.State = JobState.Resolving;
        job.Status = "جارٍ قراءة الرابط... / Resolving link...";
        ProgressChanged?.Invoke(job);

        var name = await ResolveFileNameAsync(job.Url, ct).ConfigureAwait(false);
        name = Sanitize(name);
        job.Name = name;
        var safeId = job.Id.ToString("N");
        var temporaryFolder = Path.Combine(_context.FilesDir!.AbsolutePath, "downloads");
        Directory.CreateDirectory(temporaryFolder);
        job.TemporaryPath = Path.Combine(temporaryFolder, safeId + ".part");

        var existing = File.Exists(job.TemporaryPath) ? new FileInfo(job.TemporaryPath).Length : 0;
        using var request = new HttpRequestMessage(HttpMethod.Get, job.Url);
        if (existing > 0) request.Headers.Range = new RangeHeaderValue(existing, null);

        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var responseMimeType = response.Content.Headers.ContentType?.MediaType;
        if (responseMimeType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true ||
            responseMimeType?.Contains("xhtml", StringComparison.OrdinalIgnoreCase) == true)
        {
            throw new UserFacingDownloadException(
                "الرابط الذي أدخلته يعيد صفحة ويب أو صفحة تسجيل دخول، وليس ملفاً قابلاً للتنزيل. افتح الرابط وتحقق منه ثم جرّب رابط الملف المباشر.");
        }

        var append = existing > 0 && response.StatusCode == HttpStatusCode.PartialContent;
        if (!append) existing = 0;
        var received = existing;
        var total = response.Content.Headers.ContentLength.HasValue
            ? response.Content.Headers.ContentLength.Value + existing
            : -1;
        EnsureFreeSpace(total, received, job);
        job.TotalBytes = total;
        job.State = JobState.Downloading;
        job.Status = "جارٍ التنزيل / Downloading";
        ProgressChanged?.Invoke(job);

        await using (var output = new FileStream(
                         job.TemporaryPath,
                         append ? FileMode.Append : FileMode.Create,
                         FileAccess.Write,
                         FileShare.Read,
                         65536,
                         true))
        await using (var input = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
        {
            var buffer = new byte[65536];
            var lastReport = DateTime.UtcNow;
            long lastBytes = existing;
            double speed = 0;
            while (true)
            {
                var read = await input.ReadAsync(buffer.AsMemory(), ct).ConfigureAwait(false);
                if (read == 0) break;
                await output.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                received += read;

                var now = DateTime.UtcNow;
                var elapsed = (now - lastReport).TotalSeconds;
                if (elapsed >= 0.35)
                {
                    var instant = (received - lastBytes) / Math.Max(elapsed, 0.01);
                    speed = speed <= 0 ? instant : speed * 0.65 + instant * 0.35;
                    lastReport = now;
                    lastBytes = received;
                    UpdateProgress(job, received, total, speed);
                }
            }
            await output.FlushAsync(ct).ConfigureAwait(false);
        }

        UpdateProgress(job, received, total, 0);
        job.MimeType = responseMimeType
            ?? MimeTypeMap.Singleton?.GetMimeTypeFromExtension(Path.GetExtension(name).TrimStart('.'))
            ?? "application/octet-stream";
        var stored = await _fileStore.PublishAsync(job.TemporaryPath, name, job.MimeType, ct).ConfigureAwait(false);
        File.Delete(job.TemporaryPath);
        job.PublicUri = stored.Uri;
        job.Progress = 100;
        job.ProgressText = "100%";
        job.State = JobState.Completed;
        job.Status = "اكتمل / Completed";
        job.Error = "";
        ProgressChanged?.Invoke(job);
    }

    private static HttpClient CreateClient(Context context)
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = true,
            AutomaticDecompression = DecompressionMethods.All
        };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromHours(6) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            $"Mozilla/5.0 (Linux; Android 14) EasyDownload/{AppVersion.Name(context)}");
        return client;
    }

    private async Task<string> ResolveFileNameAsync(string url, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, url);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                var disposition = response.Content.Headers.ContentDisposition;
                var candidate = disposition?.FileNameStar ?? disposition?.FileName;
                if (!string.IsNullOrWhiteSpace(candidate))
                    return Uri.UnescapeDataString(candidate.Trim('"', '\'', ' '));
            }
        }
        catch (System.OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // HEAD is not universally supported; the URL-derived name remains valid.
        }

        var path = Uri.UnescapeDataString(new Uri(url).AbsolutePath);
        var name = Path.GetFileName(path);
        return string.IsNullOrWhiteSpace(name) ? "download" : name;
    }

    private static string Sanitize(string name)
    {
        var invalid = Regex.Escape(new string(Path.GetInvalidFileNameChars()));
        var safe = Regex.Replace(name, $"[{invalid}]", "_").Trim();
        return string.IsNullOrWhiteSpace(safe) ? "download" : safe[..Math.Min(safe.Length, 140)];
    }

    private void UpdateProgress(DownloadJob job, long received, long total, double speed)
    {
        job.BytesReceived = received;
        job.TotalBytes = total;
        job.DownloadedText = FormatBytes(received);
        if (total > 0)
        {
            job.Progress = Math.Min(100, received * 100d / total);
            job.ProgressText = $"{job.Progress:0.0}%";
        }
        else
        {
            job.ProgressText = job.DownloadedText;
        }
        job.SpeedText = speed > 0 ? $"{FormatBytes((long)speed)}/s" : "";
        ProgressChanged?.Invoke(job);
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = Math.Max(0, bytes);
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return $"{value:0.##} {units[unit]}";
    }

    private void EnsureFreeSpace(long total, long existing, DownloadJob job)
    {
        var stat = new StatFs(_context.FilesDir!.AbsolutePath);
        var available = stat.AvailableBlocksLong * stat.BlockSizeLong;
        var required = total > 0 ? Math.Max(0, total - existing) : 50L * 1024 * 1024;
        var reserve = 20L * 1024 * 1024;
        if (available - required <= reserve)
        {
            job.Error =
                $"لا توجد مساحة تخزين كافية. المطلوب تقريباً {FormatBytes(required)}، والمساحة المتاحة {FormatBytes(available)}.";
            throw new UserFacingDownloadException(job.Error);
        }
    }
}

public sealed class UserFacingDownloadException(string message) : Exception(message);
