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

    protected override void AttachBaseContext(Context? baseContext)
    {
        if (baseContext is null)
            throw new InvalidOperationException("Android base context is unavailable.");

        var language = AppPreferences.GetLanguage(baseContext);
        var locale = language == "ar" ? new Locale("ar") : (Locale.English ?? new Locale("en"));
        Locale.Default = locale;
        var configuration = new Android.Content.Res.Configuration(baseContext.Resources!.Configuration!);
        configuration.SetLocale(locale);
        configuration.SetLayoutDirection(locale);
        base.AttachBaseContext(baseContext.CreateConfigurationContext(configuration));
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        SetContentView(Resource.Layout.activity_main);

        _urlInput = FindViewById<EditText>(Resource.Id.url_input);
        _startButton = FindViewById<Button>(Resource.Id.start_button);
        _jobsContainer = FindViewById<LinearLayout>(Resource.Id.jobs_container);
        _statusText = FindViewById<TextView>(Resource.Id.status_text);

        _coordinator = DownloadCoordinator.GetOrCreate(ApplicationContext!);
        _coordinator.Changed += OnDownloadsChanged;
        _startButton!.Click += (_, _) => StartDownload();

        FindViewById<Button>(Resource.Id.history_button)!.Click += (_, _) => ShowHistory();
        FindViewById<Button>(Resource.Id.settings_button)!.Click += (_, _) => ShowSettings();
        FindViewById<Button>(Resource.Id.about_button)!.Click += (_, _) => ShowAbout();

        RequestNotificationPermission();
        HandleSharedLink(Intent);
        RenderJobs();
        ResumePendingDownloads();
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        HandleSharedLink(intent);
    }

    protected override void OnDestroy()
    {
        if (_coordinator is not null)
            _coordinator.Changed -= OnDownloadsChanged;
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
        DownloadForegroundService.Start(ApplicationContext!);
        Announce(GetString(Resource.String.download_queued));
        RenderJobs();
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

    private void RenderJobs()
    {
        if (_jobsContainer is null || _coordinator is null) return;
        _jobsContainer.RemoveAllViews();

        foreach (var job in _coordinator.Jobs.OrderByDescending(job => job.CreatedAt))
        {
            var card = BuildJobCard(job);
            _jobsContainer.AddView(card);
        }

        var empty = FindViewById<TextView>(Resource.Id.empty_downloads);
        if (empty is not null)
            empty.Visibility = _coordinator.Jobs.Count == 0 ? ViewStates.Visible : ViewStates.Gone;
    }

    private View BuildJobCard(DownloadJob job)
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

        card.AddView(MakeText(job.Name, 17, true));
        card.AddView(MakeText(job.Url, 13, false));
        card.AddView(MakeText(job.Status, 14, false));

        var progress = new ProgressBar(this, null, Android.Resource.Attribute.ProgressBarStyleHorizontal)
        {
            Max = 100,
            Progress = (int)job.Progress,
            Indeterminate = job.State == JobState.Resolving
        };
        card.AddView(progress);
        card.AddView(MakeText(job.ProgressText + "  " + job.DownloadedText + "  " + job.SpeedText, 13, false));

        if (!string.IsNullOrWhiteSpace(job.Error))
            card.AddView(MakeText(job.Error, 13, false));

        var actions = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        if (job.State is JobState.Downloading or JobState.Queued or JobState.Resolving)
        {
            actions.AddView(MakeButton(GetString(Resource.String.pause), () =>
            {
                _coordinator!.Pause(job);
                DownloadForegroundService.Start(ApplicationContext!);
            }));
            actions.AddView(MakeButton(GetString(Resource.String.cancel), () => _coordinator!.Cancel(job)));
        }
        else if (job.State is JobState.Paused or JobState.Failed)
        {
            actions.AddView(MakeButton(GetString(Resource.String.resume), () =>
            {
                _coordinator!.Resume(job);
                DownloadForegroundService.Start(ApplicationContext!);
            }));
            actions.AddView(MakeButton(GetString(Resource.String.cancel), () => _coordinator!.Cancel(job)));
        }
        else if (job.State == JobState.Completed)
        {
            actions.AddView(MakeButton(GetString(Resource.String.share), () => ShareJob(job)));
        }
        card.AddView(actions);
        return card;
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

    private void ShareJob(DownloadJob job)
    {
        if (string.IsNullOrWhiteSpace(job.PublicUri)) return;
        var intent = new Intent(Intent.ActionSend);
        intent.SetType(job.MimeType ?? "*/*");
        intent.PutExtra(Intent.ExtraStream, global::Android.Net.Uri.Parse(job.PublicUri));
        intent.AddFlags(ActivityFlags.GrantReadUriPermission);
        StartActivity(Intent.CreateChooser(intent, GetString(Resource.String.share)));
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
            DownloadForegroundService.Start(ApplicationContext!);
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
        var message = entries.Count == 0
            ? GetString(Resource.String.history_empty)
            : string.Join("\n\n", entries.Select(entry =>
                $"{entry.Date:yyyy-MM-dd HH:mm}\n{entry.Name}\n{entry.Status}"));
        ShowDialog(GetString(Resource.String.history), message);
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
        var message = $"{GetString(Resource.String.app_name)} 2.2.0\n" +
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
}
