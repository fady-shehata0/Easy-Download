using System.Collections.ObjectModel;
using EasyDownload.Models;

namespace EasyDownload.Services;

public sealed class DownloadQueue(Func<DownloadJob, Task> run)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task ProcessAsync(ObservableCollection<DownloadJob> jobs)
    {
        if (!await _gate.WaitAsync(0).ConfigureAwait(false)) return;
        try
        {
            while (true)
            {
                var next = jobs.FirstOrDefault(job => job.State == JobState.Queued);
                if (next is null) return;
                await run(next).ConfigureAwait(false);
            }
        }
        finally
        {
            _gate.Release();
            if (jobs.Any(job => job.State == JobState.Queued))
                await ProcessAsync(jobs).ConfigureAwait(false);
        }
    }
}
