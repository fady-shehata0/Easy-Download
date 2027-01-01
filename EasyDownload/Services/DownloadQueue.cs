using System.Collections.ObjectModel;
using EasyDownload.Models;

namespace EasyDownload.Services;

public sealed class DownloadQueue(Func<DownloadJob, Task> run)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>
    /// Runs queued jobs sequentially. Call this from the UI thread and keep the queue loop on the
    /// same dispatcher context so ObservableCollection updates never cross threads.
    /// </summary>
    public async Task ProcessAsync(ObservableCollection<DownloadJob> jobs)
    {
        if (!await _gate.WaitAsync(0)) return;
        try
        {
            while (true)
            {
                var next = jobs.FirstOrDefault(job => job.State == JobState.Queued);
                if (next is null) break;
                try
                {
                    await run(next);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    ErrorLogService.Instance.LogException(ex, "Queue", next.Name, next.Url);
                    if (next.State is JobState.Queued or JobState.Resolving or JobState.Downloading)
                    {
                        next.Error = ex.Message;
                        next.State = JobState.Failed;
                        next.Status = AppLocalization.Instance["StatusFailed"];
                    }
                }
            }
        }
        finally
        {
            _gate.Release();
        }
    }
}
