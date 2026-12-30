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
        if (_runTask is null || _runTask.IsCompleted)
            _runTask = RunAsync();
        return StartCommandResult.NotSticky;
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

    private async Task RunAsync()
    {
        try
        {
            if (_coordinator is not null)
                await _coordinator.ProcessQueueAsync(_lifetime.Token).ConfigureAwait(false);
        }
        finally
        {
            if (_coordinator is null || !_coordinator.Jobs.Any(job => job.State == Models.JobState.Queued))
                StopForeground(StopForegroundFlags.Remove);
            StopSelf();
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
