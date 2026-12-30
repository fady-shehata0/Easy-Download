using System.Text.Json;
using System.Text.Json.Serialization;
using Android.Content;
using EasyDownload.Mobile.Models;

namespace EasyDownload.Mobile.Services;

public sealed class DownloadCoordinator
{
    private static DownloadCoordinator? _instance;
    private static readonly object Sync = new();
    private readonly Context _context;
    private readonly DirectDownloadService _service;
    private readonly SemaphoreSlim _queueGate = new(1, 1);
    private readonly string _statePath;
    private readonly string _historyPath;

    private DownloadCoordinator(Context context)
    {
        _context = context.ApplicationContext ?? context;
        _service = new DirectDownloadService(_context);
        _service.ProgressChanged += job =>
        {
            Changed?.Invoke();
            Persist();
        };
        _statePath = Path.Combine(_context.FilesDir!.AbsolutePath, "queue.json");
        _historyPath = Path.Combine(_context.FilesDir!.AbsolutePath, "history.json");
        Jobs = LoadQueue().Select(ToJob).ToList();
        foreach (var job in Jobs.Where(job => job.State is JobState.Resolving or JobState.Downloading))
        {
            job.State = JobState.Paused;
            job.Status = "متوقف مؤقتاً / Paused";
        }
        History = LoadHistory();
    }

    public static DownloadCoordinator GetOrCreate(Context context)
    {
        lock (Sync)
        {
            return _instance ??= new DownloadCoordinator(context);
        }
    }

    public List<DownloadJob> Jobs { get; }
    public List<HistoryEntry> History { get; }
    public event Action? Changed;

    public void Enqueue(string url)
    {
        var job = new DownloadJob
        {
            Url = url,
            Name = new Uri(url).Segments.LastOrDefault()?.Trim('/') ?? "download",
            State = JobState.Queued,
            Status = "في الانتظار / Queued"
        };
        Jobs.Add(job);
        Persist();
        Changed?.Invoke();
    }

    public void Pause(DownloadJob job)
    {
        if (job.State is not (JobState.Queued or JobState.Resolving or JobState.Downloading)) return;
        job.Cancellation?.Cancel();
        job.State = JobState.Paused;
        job.Status = "متوقف مؤقتاً / Paused";
        Persist();
        Changed?.Invoke();
    }

    public void Resume(DownloadJob job)
    {
        if (job.State is not (JobState.Paused or JobState.Failed)) return;
        job.State = JobState.Queued;
        job.Status = "في الانتظار / Queued";
        job.Error = "";
        Persist();
        Changed?.Invoke();
    }

    public void Cancel(DownloadJob job)
    {
        job.Cancellation?.Cancel();
        job.State = JobState.Canceled;
        job.Status = "ملغى / Canceled";
        if (!string.IsNullOrWhiteSpace(job.TemporaryPath) && File.Exists(job.TemporaryPath))
            File.Delete(job.TemporaryPath);
        Persist();
        Changed?.Invoke();
    }

    public async Task ProcessQueueAsync(CancellationToken serviceToken)
    {
        if (!await _queueGate.WaitAsync(0, serviceToken).ConfigureAwait(false)) return;
        try
        {
            while (!serviceToken.IsCancellationRequested)
            {
                var job = Jobs.FirstOrDefault(item => item.State == JobState.Queued);
                if (job is null) return;
                job.Cancellation = CancellationTokenSource.CreateLinkedTokenSource(serviceToken);
                try
                {
                    await _service.RunAsync(job, job.Cancellation.Token).ConfigureAwait(false);
                    AddHistory(job);
                }
                catch (OperationCanceledException) when (job.State is JobState.Paused or JobState.Canceled)
                {
                }
                catch (OperationCanceledException) when (serviceToken.IsCancellationRequested)
                {
                    job.State = JobState.Paused;
                    job.Status = "متوقف مؤقتاً / Paused";
                }
                catch (Exception ex)
                {
                    job.State = JobState.Failed;
                    job.Status = "فشل / Failed";
                    job.Error = FriendlyError(ex);
                    AddHistory(job);
                }
                finally
                {
                    job.Cancellation?.Dispose();
                    job.Cancellation = null;
                    Persist();
                    Changed?.Invoke();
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
        History.RemoveAll(entry => entry.Url == job.Url && entry.Name == job.Name);
        History.Insert(0, new HistoryEntry
        {
            Date = DateTime.Now,
            Name = job.Name,
            Url = job.Url,
            Status = job.Status
        });
        if (History.Count > 200)
            History.RemoveRange(200, History.Count - 200);
        SaveHistory();
    }

    private void Persist()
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
                    Error = job.Error,
                    CreatedAt = job.CreatedAt
                })
                .ToList()
        };
        Save(_statePath, JsonSerializer.Serialize(state, MobileJsonContext.Default.PersistedQueue));
    }

    private static string FriendlyError(Exception ex)
    {
        if (ex is HttpRequestException)
            return "تعذر الاتصال أو تنزيل الملف. تحقق من الشبكة ثم أعد المحاولة. / Network error. Check the connection and retry.";
        if (ex is IOException)
            return "تعذر حفظ الملف. تحقق من مساحة التخزين وصلاحياته. / Could not save the file. Check storage space and permissions.";
        return ex.Message;
    }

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
        var state = new PersistedHistory { Entries = History };
        Save(_historyPath, JsonSerializer.Serialize(state, MobileJsonContext.Default.PersistedHistory));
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
