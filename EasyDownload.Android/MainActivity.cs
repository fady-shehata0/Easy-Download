using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Widget;
using EasyDownload.Mobile.Models;
using EasyDownload.Mobile.Services;
using Locale = Java.Util.Locale;

namespace EasyDownload.Mobile;

[Activity(
    Label = "@string/app_name",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    Exported = true,
    Theme = "@style/AppTheme")]
[IntentFilter(
    [Intent.ActionSend],
    Categories = [Intent.CategoryDefault],
    DataMimeType = "text/plain")]
public sealed class MainActivity : Activity
{
    private readonly CancellationTokenSource _lifetime = new();
    private DownloadCoordinator? _coordinator;
    private EditText? _urlInput;
    private Button? _startButton;
    private LinearLayout? _jobsContainer;
    private TextView? _statusText;
    private Button? _updateButton;
    private AppUpdateInfo? _availableUpdate;
    private readonly Dictionary<Guid, JobCard> _cards = [];

    protected override void AttachBaseContext(Context? baseContext)
    {
        if (baseContext is null)
            throw new InvalidOperationException("Android base context is unavailable.");

        try
        {
            var language = AppPreferences.GetLanguage(baseContext);
            var locale = language == "ar" ? new Locale("ar") : (Locale.English ?? new Locale("en"));
            Locale.Default = locale;
            var configuration = new Android.Content.Res.Configuration(baseContext.Resources!.Configuration!);
            configuration.SetLocale(locale);
            configuration.SetLayoutDirection(locale);
            base.AttachBaseContext(baseContext.CreateConfigurationContext(configuration));
        }
        catch (Exception ex)
        {
            global::Android.Util.Log.Error("EasyDownload", ex.ToString());
            base.AttachBaseContext(baseContext);
        }
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        SetContentView(Resource.Layout.activity_main);

        _urlInput = FindViewById<EditText>(Resource.Id.url_input);
        _startButton = FindViewById<Button>(Resource.Id.start_button);
        _jobsContainer = FindViewById<LinearLayout>(Resource.Id.jobs_container);
        _statusText = FindViewById<TextView>(Resource.Id.status_text);
        _updateButton = FindViewById<Button>(Resource.Id.update_button);

        _coordinator = DownloadCoordinator.GetOrCreate(ApplicationContext!);
        _coordinator.JobChanged += OnJobChanged;
        _coordinator.CollectionChanged += OnDownloadsChanged;
        _startButton!.Click += (_, _) => StartDownload();
        _updateButton!.Click += (_, _) => OpenUpdate();
        FindViewById<TextView>(Resource.Id.version_badge)!.Text = AppVersion.Name(this);

        FindViewById<Button>(Resource.Id.history_button)!.Click += (_, _) => ShowHistory();
        FindViewById<Button>(Resource.Id.settings_button)!.Click += (_, _) => ShowSettings();
        FindViewById<Button>(Resource.Id.about_button)!.Click += (_, _) => ShowAbout();

        RequestNotificationPermission();
        HandleSharedLink(Intent);
        RenderJobs();
        ResumePendingDownloads();
        _ = CheckForUpdateAsync();
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        HandleSharedLink(intent);
    }

    protected override void OnDestroy()
    {
        if (_coordinator is not null)
        {
            _coordinator.JobChanged -= OnJobChanged;
            _coordinator.CollectionChanged -= OnDownloadsChanged;
            _coordinator.FlushPersistence();
        }
        if (!_lifetime.IsCancellationRequested)
            _lifetime.Cancel();
        base.OnDestroy();
    }

    private void StartDownload()
    {
        var url = _urlInput?.Text?.Trim() ?? "";
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            Announce(GetString(Resource.String.invalid_url));
            return;
        }

        if (IsMediaHost(uri.Host))
        {
            ShowMediaSiteNotice();
            return;
        }

        _coordinator!.Enqueue(url);
        _urlInput!.Text = "";
        StartDownloadService();
        Announce(GetString(Resource.String.download_queued));
    }

    private static bool IsMediaHost(string host) =>
        host.Contains("youtube.", StringComparison.OrdinalIgnoreCase) ||
        host.Contains("youtu.be", StringComparison.OrdinalIgnoreCase) ||
        host.Contains("soundcloud.", StringComparison.OrdinalIgnoreCase) ||
        host.Contains("vimeo.", StringComparison.OrdinalIgnoreCase) ||
        host.Contains("tiktok.", StringComparison.OrdinalIgnoreCase) ||
        host.Contains("instagram.", StringComparison.OrdinalIgnoreCase) ||
        host.Contains("facebook.", StringComparison.OrdinalIgnoreCase);

    private void HandleSharedLink(Intent? intent)
    {
        if (intent?.Action != Intent.ActionSend || intent.Type?.StartsWith("text/", StringComparison.Ordinal) != true)
            return;
        var shared = intent.GetStringExtra(Intent.ExtraText);
        if (!string.IsNullOrWhiteSpace(shared))
        {
            _urlInput!.Text = shared;
            Announce(GetString(Resource.String.shared_link_added));
        }
    }

    private void OnDownloadsChanged() =>
        RunOnUiThread(RenderJobs);

    private void OnJobChanged(DownloadJob job) =>
        RunOnUiThread(() =>
        {
            if (_cards.TryGetValue(job.Id, out var card))
                card.Update(job);
        });

    private void RenderJobs()
    {
        if (_jobsContainer is null || _coordinator is null) return;
        var activeIds = _coordinator.Jobs.Select(job => job.Id).ToHashSet();
        foreach (var removed in _cards.Where(pair => !activeIds.Contains(pair.Key)).Select(pair => pair.Key).ToList())
        {
            _jobsContainer.RemoveView(_cards[removed].Root);
            _cards.Remove(removed);
        }

        foreach (var job in _coordinator.Jobs.OrderByDescending(job => job.CreatedAt))
        {
            if (!_cards.TryGetValue(job.Id, out var card))
            {
                card = BuildJobCard(job);
                _cards[job.Id] = card;
                _jobsContainer.AddView(card.Root, 0);
            }
            card.Update(job);
        }

        var empty = FindViewById<TextView>(Resource.Id.empty_downloads);
        if (empty is not null)
            empty.Visibility = _coordinator.Jobs.Count == 0 ? ViewStates.Visible : ViewStates.Gone;
    }

    private JobCard BuildJobCard(DownloadJob job)
    {
        var card = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical
        };
        card.SetPadding(36, 28, 36, 28);
        card.SetBackgroundResource(Resource.Drawable.card_background);
        var parameters = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent);
        parameters.SetMargins(0, 0, 0, 20);
        card.LayoutParameters = parameters;
        card.ContentDescription = BuildAccessibleSummary(job);

        var name = MakeText(job.Name, 17, true);
        var url = MakeText(job.Url, 13, false);
        var status = MakeText(job.Status, 14, false);
        card.AddView(name);
        card.AddView(url);
        card.AddView(status);

        var progress = new ProgressBar(this, null, Android.Resource.Attribute.ProgressBarStyleHorizontal)
        {
            Max = 100,
            Progress = (int)job.Progress,
            Indeterminate = job.State == JobState.Resolving
        };
        card.AddView(progress);
        var metrics = MakeText("", 13, false);
        var error = MakeText("", 13, false);
        card.AddView(metrics);
        card.AddView(error);
        var actions = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var primary = MakeButton(GetString(Resource.String.pause), () =>
        {
            if (job.State is JobState.Paused or JobState.Failed)
            {
                _coordinator!.Resume(job);
                StartDownloadService();
            }
            else
            {
                _coordinator!.Pause(job);
            }
        });
        var cancel = MakeButton(GetString(Resource.String.cancel), () => _coordinator!.Cancel(job));
        actions.AddView(primary);
        actions.AddView(cancel);
        card.AddView(actions);
        return new JobCard(card, name, status, progress, metrics, error, primary);
    }

    private TextView MakeText(string text, float size, bool bold)
    {
        var view = new TextView(this)
        {
            Text = text,
            TextSize = size
        };
        view.SetTextColor(Build.VERSION.SdkInt >= BuildVersionCodes.M
            ? Resources!.GetColor(Resource.Color.text_primary, Theme)
            : Resources!.GetColor(Resource.Color.text_primary));
        if (bold) view.SetTypeface(view.Typeface, Android.Graphics.TypefaceStyle.Bold);
        view.SetPadding(0, 6, 0, 6);
        return view;
    }

    private Button MakeButton(string text, Action action)
    {
        var button = new Button(this)
        {
            Text = text
        };
        button.Click += (_, _) => action();
        return button;
    }

    private static string BuildAccessibleSummary(DownloadJob job) =>
        $"{job.Name}. {job.Status}. {job.ProgressText}. {job.DownloadedText}. {job.SpeedText}";

    private sealed class JobCard(
        LinearLayout root,
        TextView name,
        TextView status,
        ProgressBar progress,
        TextView metrics,
        TextView error,
        Button primary)
    {
        private JobState? _lastState;
        public LinearLayout Root { get; } = root;

        public void Update(DownloadJob job)
        {
            name.Text = job.Name;
            status.Text = job.Status;
            progress.Progress = (int)job.Progress;
            progress.Indeterminate = job.State == JobState.Resolving;
            metrics.Text = $"{job.ProgressText}  {job.DownloadedText}  {job.SpeedText}".Trim();
            error.Text = job.Error;
            error.Visibility = string.IsNullOrWhiteSpace(job.Error) ? ViewStates.Gone : ViewStates.Visible;
            primary.Text = job.State is JobState.Paused or JobState.Failed
                ? primary.Context!.GetString(Resource.String.resume)
                : primary.Context!.GetString(Resource.String.pause);
            if (_lastState != job.State)
            {
                Root.ContentDescription = BuildAccessibleSummary(job);
                _lastState = job.State;
            }
        }
    }

    private void Announce(string message)
    {
        if (_statusText is null) return;
        _statusText.Text = message;
        _statusText.AnnounceForAccessibility(message);
    }

    private void ResumePendingDownloads()
    {
        if (_coordinator?.Jobs.Any(job => job.State == JobState.Queued) == true)
            StartDownloadService();
    }

    private void RequestNotificationPermission()
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu &&
            CheckSelfPermission(global::Android.Manifest.Permission.PostNotifications) != Permission.Granted)
        {
            RequestPermissions([global::Android.Manifest.Permission.PostNotifications], 1001);
        }
        else if (Build.VERSION.SdkInt <= BuildVersionCodes.P &&
                 CheckSelfPermission(global::Android.Manifest.Permission.WriteExternalStorage) != Permission.Granted)
        {
            RequestPermissions([global::Android.Manifest.Permission.WriteExternalStorage], 1002);
        }
    }

    private void ShowHistory()
    {
        var entries = _coordinator?.History ?? [];
        if (entries.Count == 0)
        {
            ShowDialog(GetString(Resource.String.history), GetString(Resource.String.history_empty));
            return;
        }

        var labels = entries.Select(entry =>
            string.IsNullOrWhiteSpace(entry.PublicUri)
                ? $"{entry.Name}\n{entry.Status}"
                : $"{entry.Name}\n{GetString(Resource.String.open)}").ToArray();
        var dialog = new AlertDialog.Builder(this)!;
        dialog.SetTitle(Resource.String.history);
        dialog.SetItems(labels, (_, args) => OpenHistoryEntry(entries[args.Which]));
        dialog.SetNegativeButton(Resource.String.close, (_, _) => { });
        dialog.Show();
    }

    private void ShowSettings()
    {
        var languages = new[] { GetString(Resource.String.arabic), GetString(Resource.String.english) };
        var selected = AppPreferences.GetLanguage(this) == "ar" ? 0 : 1;
        var dialog = new AlertDialog.Builder(this)!;
        dialog.SetTitle(Resource.String.settings);
        dialog.SetSingleChoiceItems(languages, selected, (_, args) =>
        {
            AppPreferences.SetLanguage(this, args.Which == 0 ? "ar" : "en");
            Recreate();
        });
        dialog.SetNegativeButton(Resource.String.close, (_, _) => { });
        dialog.Show();
    }

    private void ShowAbout()
    {
        var message = $"{GetString(Resource.String.app_name)} {AppVersion.Name(this)}\n" +
                      $"{GetString(Resource.String.developer)}: فادي شحاته (Fady Shehata)\n\n" +
                      GetString(Resource.String.direct_download_note);
        var dialog = new AlertDialog.Builder(this)!;
        dialog.SetTitle(Resource.String.about);
        dialog.SetMessage(message);
        dialog.SetPositiveButton(Resource.String.github, (_, _) =>
        {
            var intent = new Intent(Intent.ActionView, global::Android.Net.Uri.Parse(
                "https://github.com/fady-shehata0/Easy-Download"));
            StartActivity(intent);
        });
        dialog.SetNegativeButton(Resource.String.close, (_, _) => { });
        dialog.Show();
    }

    private void ShowMediaSiteNotice()
    {
        var dialog = new AlertDialog.Builder(this)!;
        dialog.SetTitle(Resource.String.media_site_title);
        dialog.SetMessage(Resource.String.media_site_message);
        dialog.SetPositiveButton(Resource.String.open_browser, (_, _) =>
        {
            var intent = new Intent(
                Intent.ActionView,
                global::Android.Net.Uri.Parse(_urlInput?.Text ?? ""));
            StartActivity(intent);
        });
        dialog.SetNegativeButton(Resource.String.close, (_, _) => { });
        dialog.Show();
    }

    private void ShowDialog(string title, string message)
    {
        var dialog = new AlertDialog.Builder(this)!;
        dialog.SetTitle(title);
        dialog.SetMessage(message);
        dialog.SetPositiveButton(Resource.String.close, (_, _) => { });
        dialog.Show();
    }

    private void StartDownloadService()
    {
        try
        {
            DownloadForegroundService.Start(ApplicationContext!);
        }
        catch (Exception ex)
        {
            global::Android.Util.Log.Error("EasyDownload", ex.ToString());
            Announce(GetString(Resource.String.service_start_error));
        }
    }

    private void OpenHistoryEntry(HistoryEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.PublicUri))
        {
            Announce(entry.Status);
            return;
        }

        try
        {
            var intent = new Intent(Intent.ActionView);
            intent.SetDataAndType(
                global::Android.Net.Uri.Parse(entry.PublicUri),
                entry.MimeType ?? "application/octet-stream");
            intent.AddFlags(ActivityFlags.GrantReadUriPermission);
            StartActivity(Intent.CreateChooser(intent, GetString(Resource.String.open)));
        }
        catch (Exception ex)
        {
            global::Android.Util.Log.Error("EasyDownload", ex.ToString());
            Announce(GetString(Resource.String.open_file_error));
        }
    }

    private async Task CheckForUpdateAsync()
    {
        try
        {
            _availableUpdate = await new AppUpdateService()
                .CheckAsync(this, _lifetime.Token)
                .ConfigureAwait(false);
            if (_availableUpdate is null) return;
            RunOnUiThread(() =>
            {
                _updateButton!.Text = GetString(Resource.String.update_available);
                _updateButton.Visibility = ViewStates.Visible;
                _updateButton.ContentDescription =
                    GetString(Resource.String.update_available) + " " + _availableUpdate.Version;
            });
        }
        catch (System.OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            global::Android.Util.Log.Warn("EasyDownload", $"Update check failed: {ex}");
        }
    }

    private void OpenUpdate()
    {
        if (_availableUpdate is null) return;
        StartActivity(new Intent(
            Intent.ActionView,
            global::Android.Net.Uri.Parse(_availableUpdate.DownloadUrl)));
    }
}
