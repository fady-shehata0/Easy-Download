using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using Android.Content;
using EasyDownload.Mobile.Core;
using EasyDownload.Mobile.Models;

namespace EasyDownload.Mobile.Services;

public sealed class DownloadCoordinator
{
    private static DownloadCoordinator? _instance;
    private static readonly object Sync = new();
    private readonly Context _context;
    private readonly DirectDownloadService _service;
    private readonly MediaDownloadService _mediaService;
    private readonly SemaphoreSlim _queueGate = new(1, 1);
    private readonly string _statePath;
    private readonly string _historyPath;
    private readonly object _collectionSync = new();
    private readonly List<DownloadJob> _jobs = [];
    private readonly List<HistoryEntry> _history = [];
    private readonly ConcurrentDictionary<Guid, JobState> _lastStates = [];
    private readonly Timer _persistenceTimer;
    private readonly object _persistenceSync = new();
    private int _interrupted;
    private volatile bool _persistenceDirty;

    private DownloadCoordinator(Context context)
    {
        _context = context.ApplicationContext ?? context;
        _service = new DirectDownloadService(_context);
        _mediaService = new MediaDownloadService(_context);
        _service.ProgressChanged += OnJobProgress;
        _mediaService.ProgressChanged += OnJobProgress;
        _statePath = Path.Combine(_context.FilesDir!.AbsolutePath, "queue.json");
        _historyPath = Path.Combine(_context.FilesDir!.AbsolutePath, "history.json");
        _jobs.AddRange(LoadQueue().Select(ToJob).Where(job => job.State != JobState.Completed));
        foreach (var job in _jobs.Where(job => job.State is JobState.Resolving or JobState.Downloading))
        {
            job.State = JobState.Paused;
            job.Status = "متوقف مؤقتاً / Paused";
            job.Error = _context.GetString(Resource.String.interrupted_job);
            _interrupted++;
        }
        _history.AddRange(LoadHistory());
        foreach (var job in _jobs)
        {
            job.Error = ErrorMessages.Sanitize(job.Error, IsArabic);
            _lastStates[job.Id] = job.State;
        }
        _persistenceTimer = new Timer(
            _ => PersistIfDirty(),
            null,
            TimeSpan.FromSeconds(5),
            TimeSpan.FromSeconds(5));
    }

    public static DownloadCoordinator GetOrCreate(Context context)
    {
        lock (Sync)
        {
            return _instance ??= new DownloadCoordinator(context);
        }
    }

    public IReadOnlyList<DownloadJob> Jobs
    {
        get
        {
            lock (_collectionSync)
                return _jobs.ToList();
        }
    }

    public IReadOnlyList<HistoryEntry> History
    {
        get
        {
            lock (_collectionSync)
                return _history.ToList();
        }
    }
    public event Action<DownloadJob>? JobChanged;
    public event Action? CollectionChanged;

    public bool HasQueuedJobs
    {
        get
        {
            lock (_collectionSync)
                return _jobs.Any(job => job.State == JobState.Queued);
        }
    }

    /// <summary>Number of downloads stopped by the previous process ending, reported only once.</summary>
    public int TakeInterruptedCount() => Interlocked.Exchange(ref _interrupted, 0);

    public void FlushPersistence() => PersistIfDirty();

    public bool DeleteHistoryEntry(HistoryEntry entry)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(entry.PublicUri))
            {
                var deleted = _context.ContentResolver!.Delete(
                    global::Android.Net.Uri.Parse(entry.PublicUri),
                    null,
                    null);
                if (deleted == 0)
                    return false;
            }
            lock (_collectionSync)
                _history.Remove(entry);
            SaveHistory();
            CollectionChanged?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            global::Android.Util.Log.Error("EasyDownload", $"Delete history entry failed: {ex}");
            return false;
        }
    }

    public void Enqueue(string url, string format)
    {
        var suggestedName = Path.GetFileName(new Uri(url).AbsolutePath);
        var job = new DownloadJob
        {
            Url = url,
            Name = string.IsNullOrWhiteSpace(suggestedName) ? "download" : suggestedName,
            FormatKey = format,
            IsMediaDownload = DownloadUrlClassifier.IsMedia(url),
            State = JobState.Queued,
            Status = "في الانتظار / Queued"
        };
        lock (_collectionSync)
            _jobs.Add(job);
        _lastStates[job.Id] = job.State;
        PersistImmediate();
        CollectionChanged?.Invoke();
    }

    public void Pause(DownloadJob job)
    {
        if (job.State is not (JobState.Queued or JobState.Resolving or JobState.Downloading)) return;
        job.State = JobState.Paused;
        job.Status = "متوقف مؤقتاً / Paused";
        CancelRun(job);
        _lastStates[job.Id] = job.State;
        PersistImmediate();
        JobChanged?.Invoke(job);
    }

    public void Resume(DownloadJob job)
    {
        if (job.State is not (JobState.Paused or JobState.Failed)) return;
        job.State = JobState.Queued;
        job.Status = "في الانتظار / Queued";
        job.Error = "";
        _lastStates[job.Id] = job.State;
        PersistImmediate();
        JobChanged?.Invoke(job);
    }

    public void Cancel(DownloadJob job)
    {
        job.State = JobState.Canceled;
        job.Status = "ملغى / Canceled";
        CancelRun(job);
        DeleteTemporary(job.TemporaryPath);
        AddHistory(job);
        lock (_collectionSync)
            _jobs.Remove(job);
        _lastStates.TryRemove(job.Id, out _);
        PersistImmediate();
        CollectionChanged?.Invoke();
    }

    private void CancelRun(DownloadJob job)
    {
        try
        {
            job.Cancellation?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The run finished between the button press and this call.
        }
        if (job.IsMediaDownload)
            _mediaService.Cancel(job);
    }

    private static void DeleteTemporary(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
            else if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            global::Android.Util.Log.Warn("EasyDownload", $"Temporary file cleanup failed: {ex}");
        }
    }

    public async Task ProcessQueueAsync(CancellationToken serviceToken)
    {
        // Waits rather than skipping so a restarted service cannot strand jobs behind a run that is stopping.
        await _queueGate.WaitAsync(serviceToken).ConfigureAwait(false);
        try
        {
            while (!serviceToken.IsCancellationRequested)
            {
                DownloadJob? job;
                lock (_collectionSync)
                    job = _jobs.FirstOrDefault(item => item.State == JobState.Queued);
                if (job is null) return;
                var run = CancellationTokenSource.CreateLinkedTokenSource(serviceToken);
                var runToken = run.Token;
                job.Cancellation = run;
                try
                {
                    if (job.IsMediaDownload)
                        await _mediaService.RunAsync(job, runToken).ConfigureAwait(false);
                    else
                        await _service.RunAsync(job, runToken).ConfigureAwait(false);
                    AddHistory(job);
                    lock (_collectionSync)
                        _jobs.Remove(job);
                    _lastStates.TryRemove(job.Id, out _);
                    PersistImmediate();
                    CollectionChanged?.Invoke();
                }
                // Stopping a run can surface as any exception, so the token decides, not the exception type.
                // A job the user already resumed stays Queued and runs again.
                catch (Exception) when (runToken.IsCancellationRequested)
                {
                    if (serviceToken.IsCancellationRequested &&
                        job.State is JobState.Resolving or JobState.Downloading)
                    {
                        job.State = JobState.Paused;
                        job.Status = "متوقف مؤقتاً / Paused";
                    }
                }
                catch (Exception ex)
                {
                    job.State = JobState.Failed;
                    job.Status = "فشل / Failed";
                    global::Android.Util.Log.Error("EasyDownload", $"Download failed: {ex}");
                    job.Error = ErrorMessages.Describe(ex, IsArabic);
                    AddHistory(job);
                }
                finally
                {
                    job.Cancellation = null;
                    run.Dispose();
                    // yt-dlp can write after Cancel() already removed its folder.
                    if (job.State == JobState.Canceled)
                        DeleteTemporary(job.TemporaryPath);
                    PersistImmediate();
                    JobChanged?.Invoke(job);
                }
            }
        }
        finally
        {
            _queueGate.Release();
        }
    }

    private void AddHistory(DownloadJob job)
    {
        lock (_collectionSync)
        {
            _history.RemoveAll(entry => entry.Url == job.Url && entry.Name == job.Name);
            _history.Insert(0, new HistoryEntry
            {
                Date = DateTime.Now,
                Name = job.Name,
                Url = job.Url,
                Status = job.Status,
                PublicUri = job.PublicUri,
                MimeType = job.MimeType
            });
            if (_history.Count > 200)
                _history.RemoveRange(200, _history.Count - 200);
        }
        SaveHistory();
    }

    private void OnJobProgress(DownloadJob job)
    {
        JobChanged?.Invoke(job);
        if (!_lastStates.TryGetValue(job.Id, out var previousState) || previousState != job.State)
        {
            _lastStates[job.Id] = job.State;
            PersistImmediate();
        }
        else
        {
            _persistenceDirty = true;
        }
    }

    private void PersistIfDirty()
    {
        if (!_persistenceDirty) return;
        PersistImmediate();
    }

    private void PersistImmediate()
    {
        // The snapshot is taken inside the write lock so an older one can never overwrite a newer one.
        lock (_persistenceSync)
        {
            var state = new PersistedQueue
            {
                Jobs = Jobs.Where(job => job.State != JobState.Canceled)
                    .Select(job => new PersistedDownloadJob
                    {
                        Id = job.Id,
                        Url = job.Url,
                        Name = job.Name,
                        State = job.State,
                        Status = job.Status,
                        Progress = job.Progress,
                        ProgressText = job.ProgressText,
                        BytesReceived = job.BytesReceived,
                        TotalBytes = job.TotalBytes,
                        DownloadedText = job.DownloadedText,
                        SpeedText = job.SpeedText,
                        TemporaryPath = job.TemporaryPath,
                        PublicUri = job.PublicUri,
                        MimeType = job.MimeType,
                        FormatKey = job.FormatKey,
                        IsMediaDownload = job.IsMediaDownload,
                        EngineProcessId = job.EngineProcessId,
                        Error = job.Error,
                        CreatedAt = job.CreatedAt
                    })
                    .ToList()
            };
            try
            {
                Save(_statePath, JsonSerializer.Serialize(state, MobileJsonContext.Default.PersistedQueue));
                _persistenceDirty = false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                global::Android.Util.Log.Error(
                    "EasyDownload",
                    $"Queue persistence failed: {ex}");
                _persistenceDirty = true;
            }
        }
    }

    private bool IsArabic => AppPreferences.GetLanguage(_context) == "ar";

    private List<PersistedDownloadJob> LoadQueue()
    {
        try
        {
            if (!File.Exists(_statePath)) return [];
            var state = JsonSerializer.Deserialize(
                File.ReadAllText(_statePath),
                MobileJsonContext.Default.PersistedQueue);
            return state?.Jobs ?? [];
        }
        catch
        {
            return [];
        }
    }

    private List<HistoryEntry> LoadHistory()
    {
        try
        {
            if (!File.Exists(_historyPath)) return [];
            return JsonSerializer.Deserialize(
                       File.ReadAllText(_historyPath),
                       MobileJsonContext.Default.PersistedHistory)?.Entries
                   ?? [];
        }
        catch
        {
            return [];
        }
    }

    private void SaveHistory()
    {
        lock (_persistenceSync)
        {
            var state = new PersistedHistory { Entries = History.ToList() };
            try
            {
                Save(_historyPath, JsonSerializer.Serialize(state, MobileJsonContext.Default.PersistedHistory));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                global::Android.Util.Log.Error(
                    "EasyDownload",
                    $"History persistence failed: {ex}");
            }
        }
    }

    private static DownloadJob ToJob(PersistedDownloadJob value) => new()
    {
        Id = value.Id,
        Url = value.Url,
        Name = value.Name,
        State = value.State,
        Status = value.Status,
        Progress = value.Progress,
        ProgressText = value.ProgressText,
        BytesReceived = value.BytesReceived,
        TotalBytes = value.TotalBytes,
        DownloadedText = value.DownloadedText,
        SpeedText = value.SpeedText,
        TemporaryPath = value.TemporaryPath,
        PublicUri = value.PublicUri,
        MimeType = value.MimeType,
        FormatKey = value.FormatKey,
        IsMediaDownload = value.IsMediaDownload,
        Error = value.Error,
        CreatedAt = value.CreatedAt
    };

    private static void Save(string path, string json)
    {
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, path, true);
    }
}

public sealed class PersistedQueue
{
    public List<PersistedDownloadJob> Jobs { get; set; } = [];
}

public sealed class PersistedDownloadJob
{
    public Guid Id { get; set; }
    public string Url { get; set; } = "";
    public string Name { get; set; } = "";
    public JobState State { get; set; }
    public string Status { get; set; } = "";
    public double Progress { get; set; }
    public string ProgressText { get; set; } = "0%";
    public long BytesReceived { get; set; }
    public long TotalBytes { get; set; }
    public string DownloadedText { get; set; } = "";
    public string SpeedText { get; set; } = "";
    public string TemporaryPath { get; set; } = "";
    public string PublicUri { get; set; } = "";
    public string MimeType { get; set; } = "";
    public string FormatKey { get; set; } = "best";
    public string EngineProcessId { get; set; } = "";
    public bool IsMediaDownload { get; set; }
    public string Error { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public sealed class PersistedHistory
{
    public List<HistoryEntry> Entries { get; set; } = [];
}

[JsonSerializable(typeof(PersistedQueue))]
[JsonSerializable(typeof(PersistedHistory))]
internal sealed partial class MobileJsonContext : JsonSerializerContext;

static class DownloadUrlClassifier
{
    public static bool IsMedia(string url)
    {
        var directExtensions = new[] { ".mp4", ".mp3", ".m4a", ".wav", ".webm", ".zip", ".rar", ".7z", ".pdf", ".apk", ".jpg", ".png", ".iso", ".txt" };
        var uri = new Uri(url);
        return !directExtensions.Contains(Path.GetExtension(uri.AbsolutePath), StringComparer.OrdinalIgnoreCase);
    }
}
