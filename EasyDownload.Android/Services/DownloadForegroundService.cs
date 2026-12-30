using System.Runtime.Versioning;
using Android.Content;
using Android.Content.PM;
using Android.OS;

namespace EasyDownload.Mobile.Services;

[Service(
    Exported = false,
    ForegroundServiceType = ForegroundService.TypeDataSync)]
public sealed class DownloadForegroundService : Service
{
    private const int NotificationId = 7102;
    private const string ChannelId = "downloads";
    private readonly CancellationTokenSource _lifetime = new();
    private DownloadCoordinator? _coordinator;
    private Task? _runTask;
    private int _latestStartId;

    public static void Start(Context context)
    {
        var intent = new Intent(context, typeof(DownloadForegroundService));
        if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
            context.StartForegroundService(intent);
        else
            context.StartService(intent);
    }

    public override void OnCreate()
    {
        base.OnCreate();
        CreateNotificationChannel();
        _coordinator = DownloadCoordinator.GetOrCreate(ApplicationContext!);
        _coordinator.JobChanged += OnJobChanged;
        _coordinator.CollectionChanged += UpdateNotification;
        StartForeground(NotificationId, BuildNotification());
    }

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        // Every StartForegroundService call must be answered with StartForeground.
        StartForeground(NotificationId, BuildNotification());
        _latestStartId = startId;
        if (_runTask is null || _runTask.IsCompleted)
            _runTask = RunAsync();
        return StartCommandResult.NotSticky;
    }

    // Android 15+ limits dataSync services to six hours a day and crashes apps that ignore this.
    [SupportedOSPlatform("android35.0")]
    public override void OnTimeout(int startId, ForegroundService fgsType)
    {
        _lifetime.Cancel();
        StopForeground(StopForegroundFlags.Remove);
        StopSelf();
    }

    public override IBinder? OnBind(Intent? intent) => null;

    public override void OnDestroy()
    {
        if (_coordinator is not null)
        {
            _coordinator.JobChanged -= OnJobChanged;
            _coordinator.CollectionChanged -= UpdateNotification;
        }
        _lifetime.Cancel();
        base.OnDestroy();
    }

    // Runs on the main thread (the continuation returns to it), so it cannot interleave with OnStartCommand.
    private async Task RunAsync()
    {
        var token = _lifetime.Token;
        try
        {
            // A job resumed just as the queue drains is picked up by another pass.
            while (_coordinator is { } coordinator && !token.IsCancellationRequested)
            {
                await Task.Run(() => coordinator.ProcessQueueAsync(token));
                if (!coordinator.HasQueuedJobs) break;
            }
        }
        catch (System.OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            global::Android.Util.Log.Error("EasyDownload", $"Download service stopped: {ex}");
        }
        finally
        {
            StopForeground(StopForegroundFlags.Remove);
            StopSelf(_latestStartId);
        }
    }

    private void UpdateNotification()
    {
        var manager = (NotificationManager)GetSystemService(NotificationService)!;
        manager.Notify(NotificationId, BuildNotification());
    }

    private void OnJobChanged(Models.DownloadJob _) => UpdateNotification();

    private Notification BuildNotification()
    {
        var pending = PendingIntent.GetActivity(
            this,
            0,
            new Intent(this, typeof(MainActivity)),
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);
        var active = _coordinator?.Jobs.FirstOrDefault(job =>
            job.State is Models.JobState.Resolving or Models.JobState.Downloading);
        var builder = Build.VERSION.SdkInt >= BuildVersionCodes.O
            ? new Notification.Builder(this, ChannelId)
            : new Notification.Builder(this);
        builder
            .SetSmallIcon(Resource.Mipmap.appicon)
            .SetContentTitle(GetString(Resource.String.app_name))
            .SetContentText(active?.Status ?? GetString(Resource.String.download_service))
            .SetContentIntent(pending)
            .SetOnlyAlertOnce(true)
            .SetOngoing(true);
        if (active is not null)
            builder.SetProgress(100, (int)active.Progress, active.State == Models.JobState.Resolving);
        return builder.Build();
    }

    private void CreateNotificationChannel()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.O) return;
        var channel = new NotificationChannel(ChannelId, GetString(Resource.String.download_channel), NotificationImportance.Low);
        var manager = (NotificationManager)GetSystemService(NotificationService)!;
        manager.CreateNotificationChannel(channel);
    }
}
