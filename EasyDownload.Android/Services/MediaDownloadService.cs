using Android.Content;
using Android.OS;
using Android.Webkit;
using Com.Yausername.Ffmpeg;
using Com.Yausername.Youtubedl_android;
using EasyDownload.Mobile.Core;
using EasyDownload.Mobile.Models;

namespace EasyDownload.Mobile.Services;

public sealed class MediaDownloadService
{
    private readonly Context _context;
    private static readonly SemaphoreSlim Initialization = new(1, 1);
    private static bool _initialized;

    public event Action<DownloadJob>? ProgressChanged;

    public MediaDownloadService(Context context)
    {
        _context = context.ApplicationContext ?? context;
    }

    public async Task RunAsync(DownloadJob job, CancellationToken ct)
    {
        await EnsureInitializedAsync(ct).ConfigureAwait(false);
        job.State = JobState.Resolving;
        job.Status = "جارٍ قراءة معلومات الوسائط... / Reading media information...";
        ProgressChanged?.Invoke(job);

        // yt-dlp needs plain File access, which scoped storage only grants inside the app's own folders.
        var storageRoot = _context.GetExternalFilesDir(null) ?? _context.FilesDir
            ?? throw new DownloadException(DownloadErrorKind.AppStorage);
        var workFolder = Path.Combine(storageRoot.AbsolutePath, "media", job.Id.ToString("N"));
        Directory.CreateDirectory(workFolder);
        job.TemporaryPath = workFolder;
        EnsureFreeSpace(workFolder);

        job.EngineProcessId = job.Id.ToString("N");
        var request = new YoutubeDLRequest(job.Url);
        request.AddOption("-o", Path.Combine(workFolder, "%(title).150B [%(id)s].%(ext)s"));
        request.AddOption("--no-playlist");
        // Keep Arabic (and other non-ASCII) titles; only strip characters shared storage rejects.
        // The .150B output template keeps the byte length legal, since --trim-filenames counts characters.
        request.AddOption("--windows-filenames");
        request.AddOption("--trim-filenames", "150");
        request.AddOption("--continue");
        request.AddOption("--no-mtime");
        request.AddOption("--merge-output-format", "mp4");
        request.AddOption("-f", FormatSelector(job.FormatKey));
        if (job.FormatKey is "mp3" or "m4a" or "wav")
        {
            request.AddOption("--extract-audio");
            request.AddOption("--audio-format", job.FormatKey);
            if (job.FormatKey == "mp3")
                request.AddOption("--audio-quality", "0");
        }

        using var registration = ct.Register(() =>
            YoutubeDL.Instance.DestroyProcessById(job.EngineProcessId));
        var callback = new ProgressFunction((progress, eta, line) =>
        {
            if (ct.IsCancellationRequested) return;
            job.Progress = Math.Clamp(progress, 0, 100);
            job.ProgressText = $"{job.Progress:0.0}%";
            job.Status = progress < 100
                ? "جارٍ تنزيل الوسائط / Downloading media"
                : "جارٍ تجهيز الملف / Preparing file";
            if (eta > 0)
                job.SpeedText = $"ETA {TimeSpan.FromSeconds(eta):hh\\:mm\\:ss}";
            ProgressChanged?.Invoke(job);
        });

        var info = await RunEngineAsync(() => YoutubeDL.Instance.GetInfo(job.Url), ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        job.Name = info.Title ?? job.Name;
        job.State = JobState.Downloading;
        job.Status = "جارٍ تنزيل الوسائط / Downloading media";
        ProgressChanged?.Invoke(job);

        var response = await RunEngineAsync(
            () => YoutubeDL.Instance.Execute(request, job.EngineProcessId, true, callback),
            ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (response.ExitCode != 0)
            throw new DownloadException(ErrorMessages.ClassifyEngine(response.Err));

        var outputFile = FindOutput(workFolder)
            ?? throw new DownloadException(DownloadErrorKind.OutputMissing);

        job.Name = outputFile.Name;
        job.MimeType = MimeTypeMap.Singleton?.GetMimeTypeFromExtension(
            outputFile.Extension.TrimStart('.').ToLowerInvariant()) ?? "application/octet-stream";
        job.BytesReceived = outputFile.Length;
        job.TotalBytes = outputFile.Length;
        job.DownloadedText = FormatBytes(outputFile.Length);
        job.Status = "جارٍ الحفظ في التنزيلات / Saving to Downloads";
        ProgressChanged?.Invoke(job);
        var stored = await new AndroidFileStore(_context)
            .PublishAsync(outputFile.FullName, outputFile.Name, job.MimeType, ct)
            .ConfigureAwait(false);
        job.PublicUri = stored.Uri;
        DeleteWorkFolder(workFolder);
        job.Progress = 100;
        job.ProgressText = "100%";
        job.SpeedText = "";
        job.State = JobState.Completed;
        job.Status = "اكتمل / Completed";
        job.Error = "";
        ProgressChanged?.Invoke(job);
    }

    public async Task<string> GetVersionAsync(CancellationToken ct = default)
    {
        await EnsureInitializedAsync(ct).ConfigureAwait(false);
        var stored = YoutubeDL.Instance.Version(_context);
        if (!string.IsNullOrWhiteSpace(stored))
            return stored.Trim();
        var request = new YoutubeDLRequest("https://example.com");
        request.AddOption("--version");
        var response = await Task.Run(
            () => YoutubeDL.Instance.Execute(request),
            ct).ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(response.Out)
            ? "bundled 0.18.1"
            : response.Out.Trim();
    }

    public async Task<string> UpdateEngineAsync(CancellationToken ct = default)
    {
        await EnsureInitializedAsync(ct).ConfigureAwait(false);
        var status = await Task.Run(
            () => YoutubeDL.Instance.UpdateYoutubeDL(_context, YoutubeDL.UpdateChannel.STABLE.Instance),
            ct).ConfigureAwait(false);
        return status?.ToString() ?? "Updated";
    }

    public void Cancel(DownloadJob job)
    {
        if (!string.IsNullOrWhiteSpace(job.EngineProcessId))
            YoutubeDL.Instance.DestroyProcessById(job.EngineProcessId);
    }

    private async Task EnsureInitializedAsync(CancellationToken ct)
    {
        if (_initialized) return;
        await Initialization.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_initialized) return;
            await Task.Run(() =>
            {
                YoutubeDL.Instance.Init(_context);
                FFmpeg.Instance.Init(_context);
            }, ct).ConfigureAwait(false);
            _initialized = true;
        }
        finally
        {
            Initialization.Release();
        }
    }

    private static string FormatSelector(string format) => format switch
    {
        "1080" => "bv*[height<=1080][ext=mp4]+ba[ext=m4a]/b[height<=1080]/b",
        "720" => "bv*[height<=720][ext=mp4]+ba[ext=m4a]/b[height<=720]/b",
        "480" => "bv*[height<=480][ext=mp4]+ba[ext=m4a]/b[height<=480]/b",
        "360" => "bv*[height<=360][ext=mp4]+ba[ext=m4a]/b[height<=360]/b",
        "mp3" or "m4a" or "wav" => "ba/b",
        "audio" => "ba[ext=m4a]/ba/b",
        _ => "bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/bv*+ba/b"
    };

    private static FileInfo? FindOutput(string folder) =>
        new DirectoryInfo(folder)
            .EnumerateFiles("*", SearchOption.TopDirectoryOnly)
            .Where(file => file.Extension is not ".part" and not ".ytdl")
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .FirstOrDefault();

    private static void DeleteWorkFolder(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            global::Android.Util.Log.Warn("EasyDownload", $"Temporary folder cleanup failed: {ex}");
        }
    }

    // youtubedl-android throws with yt-dlp's stderr as the message, also when the process is destroyed
    // for a pause or cancel. The call itself is not cancellable, so the token is checked around it.
    private static async Task<T> RunEngineAsync<T>(Func<T> action, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            return await Task.Run(action).ConfigureAwait(false);
        }
        catch (Java.Lang.Exception ex)
        {
            ct.ThrowIfCancellationRequested();
            global::Android.Util.Log.Error("EasyDownload", $"Engine failed: {ex.Message}");
            throw new DownloadException(ErrorMessages.ClassifyEngine(ex.Message), inner: ex);
        }
    }

    private static void EnsureFreeSpace(string folder)
    {
        var stat = new StatFs(folder);
        var available = stat.AvailableBlocksLong * stat.BlockSizeLong;
        if (available < 100L * 1024 * 1024)
            throw new DownloadException(DownloadErrorKind.NoSpace, availableBytes: available);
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

    private sealed class ProgressFunction(Action<float, long, string> callback)
        : Java.Lang.Object, Kotlin.Jvm.Functions.IFunction3
    {
        public Java.Lang.Object? Invoke(
            Java.Lang.Object? progress,
            Java.Lang.Object? etaSeconds,
            Java.Lang.Object? line)
        {
            var progressValue = progress is Java.Lang.Float number ? number.FloatValue() : 0;
            var etaValue = etaSeconds is Java.Lang.Long eta ? eta.LongValue() : 0;
            callback(progressValue, etaValue, line?.ToString() ?? "");
            return Kotlin.Unit.Instance;
        }
    }
}
