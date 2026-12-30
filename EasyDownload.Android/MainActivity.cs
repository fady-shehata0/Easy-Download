using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Provider;
using Android.Views;
using Android.Widget;
using EasyDownload.Mobile.Core;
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
    private static readonly (string Key, int Label)[] Formats =
    [
        ("best", Resource.String.format_best),
        ("1080", Resource.String.format_1080),
        ("720", Resource.String.format_720),
        ("480", Resource.String.format_480),
        ("360", Resource.String.format_360),
        ("mp3", Resource.String.format_mp3),
        ("m4a", Resource.String.format_m4a),
        ("wav", Resource.String.format_wav),
        ("audio", Resource.String.format_audio)
    ];

    private static readonly (string Key, int Label)[] Themes =
    [
        ("system", Resource.String.theme_system),
        ("light", Resource.String.theme_light),
        ("dark", Resource.String.theme_dark),
        ("contrast", Resource.String.theme_contrast)
    ];

    private readonly CancellationTokenSource _lifetime = new();
    private const string TabStateKey = "tab";
    private const string AnnouncementStateKey = "announcement";
    private readonly Dictionary<Guid, JobCard> _cards = [];
    private readonly Dictionary<HistoryEntry, LinearLayout> _fileCards = [];
    private readonly Dictionary<Guid, JobState> _announcedStates = [];
    private readonly HashSet<Guid> _startAnnounced = [];
    private Tab _currentTab;
    private int _pendingAnnouncement;
    private DownloadCoordinator? _coordinator;
    private EditText? _urlInput;
    private Spinner? _formatSpinner;
    private TextView? _statusText;
    private Button? _updateButton;
    private LinearLayout? _jobsContainer;
    private LinearLayout? _filesContainer;
    private AppUpdateInfo? _availableUpdate;
    private bool _initializingSettings;

    protected override void AttachBaseContext(Context? baseContext)
    {
        if (baseContext is null)
            throw new InvalidOperationException("Android base context is unavailable.");
        try
        {
            var language = AppPreferences.GetLanguage(baseContext);
            var locale = language == "ar" ? new Locale("ar") : new Locale("en");
            Locale.Default = locale;
            var configuration = new Android.Content.Res.Configuration(baseContext.Resources!.Configuration!);
            configuration.SetLocale(locale);
            configuration.SetLayoutDirection(locale);
            configuration.FontScale = AppPreferences.GetLargeText(baseContext) ? 1.25f : 1f;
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
        var visualMode = AppPreferences.GetTheme(this);
        if (visualMode == "system" &&
            (Resources!.Configuration!.UiMode & Android.Content.Res.UiMode.NightMask) ==
            Android.Content.Res.UiMode.NightYes)
        {
            visualMode = "dark";
        }
        SetTheme(visualMode switch
        {
            "dark" => Resource.Style.AppThemeDark,
            "contrast" => Resource.Style.AppThemeContrast,
            _ => Resource.Style.AppTheme
        });
        base.OnCreate(savedInstanceState);
        SetContentView(Resource.Layout.activity_main);

        _urlInput = FindViewById<EditText>(Resource.Id.url_input);
        _formatSpinner = FindViewById<Spinner>(Resource.Id.format_spinner);
        _statusText = FindViewById<TextView>(Resource.Id.status_text);
        _updateButton = FindViewById<Button>(Resource.Id.update_button);
        _jobsContainer = FindViewById<LinearLayout>(Resource.Id.jobs_container);
        _filesContainer = FindViewById<LinearLayout>(Resource.Id.files_container);

        _coordinator = DownloadCoordinator.GetOrCreate(ApplicationContext!);
        foreach (var job in _coordinator.Jobs)
        {
            _announcedStates[job.Id] = job.State;
            if (job.State == JobState.Downloading)
                _startAnnounced.Add(job.Id);
        }
        _coordinator.JobChanged += OnJobChanged;
        _coordinator.CollectionChanged += OnDownloadsChanged;

        var versionBadge = FindViewById<TextView>(Resource.Id.version_badge)!;
        versionBadge.Text = AppVersion.Name(this);
        versionBadge.ContentDescription = GetString(Resource.String.version_description, AppVersion.Name(this));
        FindViewById<Button>(Resource.Id.start_button)!.Click += (_, _) => StartDownload();
        _updateButton!.Click += (_, _) => OpenUpdate();
        WireNavigation();
        WireMoreActions();
        ConfigureSettings();
        RefreshStorageSummary();
        RenderJobs();
        RenderFiles();
        ShowTab((Tab)(savedInstanceState?.GetInt(TabStateKey) ?? (int)Tab.Home));
        ApplyVisualDescriptions();
        var announcement = savedInstanceState?.GetInt(AnnouncementStateKey) ?? 0;
        if (announcement != 0)
            _statusText!.PostDelayed(() => Announce(GetString(announcement)), 800);
        RequestNotificationPermission();
        HandleSharedLink(Intent);
        ResumePendingDownloads();
        if (_coordinator.TakeInterruptedCount() > 0)
            _statusText!.PostDelayed(() => Announce(GetString(Resource.String.interrupted_announcement)), 800);
        _ = LoadEngineVersionAsync();
        _ = CheckForUpdateAsync(false);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        HandleSharedLink(intent);
    }

    protected override void OnSaveInstanceState(Bundle outState)
    {
        outState.PutInt(TabStateKey, (int)_currentTab);
        outState.PutInt(AnnouncementStateKey, _pendingAnnouncement);
        base.OnSaveInstanceState(outState);
    }

    protected override void OnDestroy()
    {
        if (_coordinator is not null)
        {
            _coordinator.JobChanged -= OnJobChanged;
            _coordinator.CollectionChanged -= OnDownloadsChanged;
            _coordinator.FlushPersistence();
        }
        _lifetime.Cancel();
        base.OnDestroy();
    }

    private void WireNavigation()
    {
        FindViewById<Button>(Resource.Id.tab_home)!.Click += (_, _) => ShowTab(Tab.Home);
        FindViewById<Button>(Resource.Id.tab_downloads)!.Click += (_, _) => ShowTab(Tab.Downloads);
        FindViewById<Button>(Resource.Id.tab_settings)!.Click += (_, _) => ShowTab(Tab.Settings);
        FindViewById<Button>(Resource.Id.tab_more)!.Click += (_, _) => ShowTab(Tab.More);
        FindViewById<Button>(Resource.Id.top_more_button)!.Click += (_, _) => ShowTopMenu();
    }

    private void WireMoreActions()
    {
        FindViewById<Button>(Resource.Id.about_button)!.Click += (_, _) => ShowAbout();
        FindViewById<Button>(Resource.Id.contact_button)!.Click += (_, _) => ShowContact();
        FindViewById<Button>(Resource.Id.help_button)!.Click += (_, _) =>
            ShowDialog(GetString(Resource.String.help), GetString(Resource.String.help_message));
        FindViewById<Button>(Resource.Id.license_button)!.Click += (_, _) =>
            ShowDialog(GetString(Resource.String.license), GetString(Resource.String.license_message));
        FindViewById<Button>(Resource.Id.github_button)!.Click +=
            (_, _) => OpenUrl("https://github.com/fady-shehata0/Easy-Download");
        FindViewById<Button>(Resource.Id.more_update_button)!.Click +=
            (_, _) => _ = CheckForUpdateAsync(true);
        FindViewById<Button>(Resource.Id.update_engine_button)!.Click +=
            (_, _) => _ = UpdateEngineAsync();
        FindViewById<Button>(Resource.Id.check_app_update_button)!.Click +=
            (_, _) => _ = CheckForUpdateAsync(true);
    }

    private void ShowTab(Tab tab)
    {
        FindViewById(Resource.Id.home_panel)!.Visibility = tab == Tab.Home ? ViewStates.Visible : ViewStates.Gone;
        FindViewById(Resource.Id.downloads_panel)!.Visibility = tab == Tab.Downloads ? ViewStates.Visible : ViewStates.Gone;
        FindViewById(Resource.Id.settings_panel)!.Visibility = tab == Tab.Settings ? ViewStates.Visible : ViewStates.Gone;
        FindViewById(Resource.Id.more_panel)!.Visibility = tab == Tab.More ? ViewStates.Visible : ViewStates.Gone;
        _currentTab = tab;
        foreach (var (id, value) in new[]
                 {
                     (Resource.Id.tab_home, Tab.Home), (Resource.Id.tab_downloads, Tab.Downloads),
                     (Resource.Id.tab_settings, Tab.Settings), (Resource.Id.tab_more, Tab.More)
                 })
        {
            var button = FindViewById<Button>(id)!;
            button.Selected = value == tab;
            button.SetTypeface(null, value == tab
                ? Android.Graphics.TypefaceStyle.Bold
                : Android.Graphics.TypefaceStyle.Normal);
        }
        if (tab == Tab.Downloads)
            RenderFiles();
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

        var format = Formats[Math.Max(0, _formatSpinner?.SelectedItemPosition ?? 0)].Key;
        _coordinator!.Enqueue(url, format);
        _urlInput!.Text = "";
        StartDownloadService();
        Announce(GetString(Resource.String.download_queued));
    }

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
        RunOnUiThread(() =>
        {
            RenderJobs();
            RenderFiles();
        });

    private void OnJobChanged(DownloadJob job)
    {
        var (state, name, error) = (job.State, job.Name, job.Error);
        RunOnUiThread(() =>
        {
            if (_cards.TryGetValue(job.Id, out var card))
                card.Update(job);
            AnnounceJobState(job.Id, state, name, error);
        });
    }

    // Speaks only state transitions; progress percentages are never announced.
    private void AnnounceJobState(Guid id, JobState state, string name, string error)
    {
        var previous = _announcedStates.GetValueOrDefault(id, JobState.Queued);
        if (previous == state) return;
        _announcedStates[id] = state;
        var message = state switch
        {
            JobState.Downloading when _startAnnounced.Add(id) => GetString(Resource.String.job_started, name),
            JobState.Completed => GetString(Resource.String.job_completed, name,
                "Downloads/" + AppPreferences.GetDownloadFolder(this)),
            JobState.Failed => GetString(Resource.String.job_failed, name, error),
            JobState.Paused => GetString(Resource.String.job_paused, name),
            JobState.Queued when previous is JobState.Paused or JobState.Failed =>
                GetString(Resource.String.job_resumed, name),
            JobState.Canceled => GetString(Resource.String.job_canceled, name),
            _ => null
        };
        if (message is not null)
            Announce(message);
    }

    private void RenderJobs()
    {
        if (_jobsContainer is null || _coordinator is null) return;
        var jobs = _coordinator.Jobs.OrderByDescending(job => job.CreatedAt).ToList();
        var activeIds = jobs.Select(job => job.Id).ToHashSet();
        foreach (var removed in _cards.Keys.Where(id => !activeIds.Contains(id)).ToList())
        {
            _jobsContainer.RemoveView(_cards[removed].Root);
            _cards.Remove(removed);
        }
        for (var index = 0; index < jobs.Count; index++)
        {
            var job = jobs[index];
            if (!_cards.TryGetValue(job.Id, out var card))
            {
                card = BuildJobCard(job);
                _cards[job.Id] = card;
                _jobsContainer.AddView(card.Root, Math.Min(index, _jobsContainer.ChildCount));
            }
            card.Update(job);
        }
        FindViewById<TextView>(Resource.Id.empty_downloads)!.Visibility =
            jobs.Count == 0 ? ViewStates.Visible : ViewStates.Gone;
        ApplyVisualDescriptions();
    }

    private JobCard BuildJobCard(DownloadJob job)
    {
        var card = NewCard();
        var name = MakeText(job.Name, 17, true);
        var status = MakeText(job.Status, 14, false);
        var progress = new ProgressBar(this, null, Android.Resource.Attribute.ProgressBarStyleHorizontal)
        {
            Max = 100
        };
        var metrics = MakeText("", 13, false);
        var error = MakeText("", 13, false);
        // TalkBack reads the card as "name. state"; the progress bar would repeat every percentage.
        card.Focusable = true;
        card.ImportantForAccessibility = ImportantForAccessibility.Yes;
        name.ImportantForAccessibility = ImportantForAccessibility.No;
        status.ImportantForAccessibility = ImportantForAccessibility.No;
        progress.ImportantForAccessibility = ImportantForAccessibility.No;
        card.AddView(name);
        card.AddView(MakeText(job.Url, 13, false));
        card.AddView(status);
        card.AddView(progress);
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
        actions.AddView(primary);
        var cancel = MakeButton(GetString(Resource.String.cancel), () =>
        {
            var jobName = job.Name;
            _coordinator!.Cancel(job);
            AnnounceJobState(job.Id, JobState.Canceled, jobName, "");
        });
        actions.AddView(cancel);
        card.AddView(actions);
        return new JobCard(card, name, status, progress, metrics, error, primary, cancel);
    }

    private void RenderFiles()
    {
        if (_filesContainer is null || _coordinator is null) return;
        var entries = _coordinator.History
            .Where(entry => !string.IsNullOrWhiteSpace(entry.PublicUri))
            .ToList();
        // Cards are kept between renders so TalkBack does not lose its focus.
        foreach (var removed in _fileCards.Keys.Except(entries).ToList())
        {
            _filesContainer.RemoveView(_fileCards[removed]);
            _fileCards.Remove(removed);
        }
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            if (_fileCards.ContainsKey(entry)) continue;
            var card = BuildFileCard(entry);
            _fileCards[entry] = card;
            _filesContainer.AddView(card, Math.Min(index, _filesContainer.ChildCount));
        }
        FindViewById<TextView>(Resource.Id.empty_files)!.Visibility =
            entries.Count == 0 ? ViewStates.Visible : ViewStates.Gone;
        ApplyVisualDescriptions();
    }

    private LinearLayout BuildFileCard(HistoryEntry entry)
    {
        var card = NewCard();
        var date = entry.Date.ToString("yyyy-MM-dd HH:mm");
        foreach (var text in new[]
                 {
                     MakeText(entry.Name, 17, true),
                     MakeText(entry.Status, 13, false),
                     MakeText(date, 12, false)
                 })
        {
            text.ImportantForAccessibility = ImportantForAccessibility.No;
            card.AddView(text);
        }
        var actions = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        foreach (var (label, action) in new (int, Action)[]
                 {
                     (Resource.String.open, () => OpenHistoryEntry(entry)),
                     (Resource.String.share, () => ShareHistoryEntry(entry)),
                     (Resource.String.delete_file, () => ConfirmDelete(entry))
                 })
        {
            var button = MakeButton(GetString(label), action);
            button.ContentDescription = GetString(Resource.String.action_for, GetString(label), entry.Name);
            actions.AddView(button);
        }
        card.AddView(actions);
        card.Focusable = true;
        card.LongClickable = true;
        card.LongClick += (_, _) => ShowFileActions(entry);
        card.ContentDescription = $"{entry.Name}. {date}. {GetString(Resource.String.file_card_hint)}";
        return card;
    }

    private LinearLayout NewCard()
    {
        var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
        card.SetPadding(36, 28, 36, 28);
        card.SetBackgroundResource(Resource.Drawable.card_background);
        var parameters = new LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MatchParent,
            ViewGroup.LayoutParams.WrapContent);
        parameters.SetMargins(0, 0, 0, 20);
        card.LayoutParameters = parameters;
        return card;
    }

    private TextView MakeText(string text, float size, bool bold)
    {
        var view = new TextView(this) { Text = text, TextSize = size };
        view.SetTextColor(Build.VERSION.SdkInt >= BuildVersionCodes.M
            ? Resources!.GetColor(Resource.Color.text_primary, Theme)
            : Resources!.GetColor(Resource.Color.text_primary));
        if (bold) view.SetTypeface(view.Typeface, Android.Graphics.TypefaceStyle.Bold);
        view.SetPadding(0, 6, 0, 6);
        return view;
    }

    private Button MakeButton(string text, Action action)
    {
        var button = new Button(this) { Text = text };
        button.Click += (_, _) => action();
        return button;
    }

    private sealed class JobCard(
        LinearLayout root,
        TextView name,
        TextView status,
        ProgressBar progress,
        TextView metrics,
        TextView error,
        Button primary,
        Button cancel)
    {
        public LinearLayout Root { get; } = root;

        public void Update(DownloadJob job)
        {
            var context = Root.Context!;
            SetText(name, job.Name);
            SetText(status, job.Status);
            progress.Progress = (int)job.Progress;
            progress.Indeterminate = job.State == JobState.Resolving;
            SetText(metrics, $"{job.ProgressText}  {job.DownloadedText}  {job.SpeedText}".Trim());
            SetText(error, job.Error);
            error.Visibility = string.IsNullOrWhiteSpace(job.Error) ? ViewStates.Gone : ViewStates.Visible;
            var primaryLabel = context.GetString(job.State is JobState.Paused or JobState.Failed
                ? Resource.String.resume
                : Resource.String.pause);
            SetText(primary, primaryLabel);
            SetDescription(primary, context.GetString(Resource.String.action_for, primaryLabel, job.Name));
            SetDescription(cancel, context.GetString(Resource.String.action_for,
                context.GetString(Resource.String.cancel), job.Name));
            var state = context.GetString(job.State switch
            {
                JobState.Queued => Resource.String.state_queued,
                JobState.Resolving => Resource.String.state_resolving,
                JobState.Downloading => Resource.String.state_downloading,
                JobState.Paused => Resource.String.state_paused,
                JobState.Failed => Resource.String.state_failed,
                JobState.Completed => Resource.String.state_completed,
                _ => Resource.String.state_canceled
            });
            SetDescription(Root, $"{job.Name}. {state}");
        }

        // Unchanged values are skipped so a focused view is not re-read on every progress tick.
        private static void SetText(TextView view, string value)
        {
            if (view.Text != value)
                view.Text = value;
        }

        private static void SetDescription(View view, string value)
        {
            if (view.ContentDescription == value) return;
            view.ContentDescription = value;
            if (Build.VERSION.SdkInt >= BuildVersionCodes.O && view.TooltipText is not null)
                view.TooltipText = value;
        }
    }

    private void ConfigureSettings()
    {
        _initializingSettings = true;
        SetSpinner(_formatSpinner!, Formats.Select(item => GetString(item.Label)).ToList(),
            Formats.ToList().FindIndex(item => item.Key == AppPreferences.GetFormat(this)));
        var languageSpinner = FindViewById<Spinner>(Resource.Id.language_spinner)!;
        SetSpinner(languageSpinner, [GetString(Resource.String.arabic), GetString(Resource.String.english)],
            AppPreferences.GetLanguage(this) == "ar" ? 0 : 1);
        var defaultSpinner = FindViewById<Spinner>(Resource.Id.default_format_spinner)!;
        SetSpinner(defaultSpinner, Formats.Select(item => GetString(item.Label)).ToList(),
            Formats.ToList().FindIndex(item => item.Key == AppPreferences.GetFormat(this)));
        var themeSpinner = FindViewById<Spinner>(Resource.Id.theme_spinner)!;
        SetSpinner(themeSpinner, Themes.Select(item => GetString(item.Label)).ToList(),
            Themes.ToList().FindIndex(item => item.Key == AppPreferences.GetTheme(this)));
        var largeText = FindViewById<CheckBox>(Resource.Id.large_text_checkbox)!;
        largeText.Checked = AppPreferences.GetLargeText(this);
        var descriptions = FindViewById<CheckBox>(Resource.Id.descriptions_checkbox)!;
        descriptions.Checked = AppPreferences.GetVisualDescriptions(this);
        _initializingSettings = false;

        _formatSpinner.ItemSelected += (_, args) =>
        {
            if (_initializingSettings) return;
            AppPreferences.SetFormat(this, Formats[args.Position].Key);
        };
        defaultSpinner.ItemSelected += (_, args) =>
        {
            if (_initializingSettings) return;
            AppPreferences.SetFormat(this, Formats[args.Position].Key);
            _formatSpinner.SetSelection(args.Position);
        };
        languageSpinner.ItemSelected += (_, args) =>
        {
            if (_initializingSettings) return;
            var language = args.Position == 0 ? "ar" : "en";
            if (language == AppPreferences.GetLanguage(this)) return;
            AppPreferences.SetLanguage(this, language);
            RecreateAndAnnounce(Resource.String.language_changed);
        };
        themeSpinner.ItemSelected += (_, args) =>
        {
            if (_initializingSettings) return;
            if (Themes[args.Position].Key == AppPreferences.GetTheme(this)) return;
            AppPreferences.SetTheme(this, Themes[args.Position].Key);
            RecreateAndAnnounce(Resource.String.theme_changed);
        };
        largeText.CheckedChange += (_, args) =>
        {
            if (_initializingSettings) return;
            AppPreferences.SetLargeText(this, args.IsChecked);
            RecreateAndAnnounce(args.IsChecked ? Resource.String.large_text_on : Resource.String.large_text_off);
        };
        descriptions.CheckedChange += (_, args) =>
        {
            if (_initializingSettings) return;
            AppPreferences.SetVisualDescriptions(this, args.IsChecked);
            ApplyVisualDescriptions();
            Announce(GetString(args.IsChecked
                ? Resource.String.descriptions_on
                : Resource.String.descriptions_off));
        };
        FindViewById<Button>(Resource.Id.change_folder_button)!.Click += (_, _) => ChangeFolder();
        RefreshStorageSummary();
    }

    private void RecreateAndAnnounce(int message)
    {
        _pendingAnnouncement = message;
        Recreate();
    }

    private void ApplyVisualDescriptions()
    {
        if (Build.VERSION.SdkInt < BuildVersionCodes.O)
            return;
        var root = FindViewById(Resource.Id.root_layout) as ViewGroup;
        if (root is null) return;
        var enabled = AppPreferences.GetVisualDescriptions(this);
        foreach (var view in Walk(root))
        {
            if (view is not Button button || string.IsNullOrWhiteSpace(button.ContentDescription))
                continue;
            button.TooltipText = enabled ? button.ContentDescription : null;
        }
    }

    private static IEnumerable<View> Walk(ViewGroup root)
    {
        for (var index = 0; index < root.ChildCount; index++)
        {
            var child = root.GetChildAt(index);
            if (child is null) continue;
            yield return child;
            if (child is ViewGroup group)
            {
                foreach (var nested in Walk(group))
                    yield return nested;
            }
        }
    }

    private void SetSpinner(Spinner spinner, IList<string> labels, int selected)
    {
        spinner.Adapter = new ArrayAdapter<string>(
            this,
            Android.Resource.Layout.SimpleSpinnerDropDownItem,
            labels);
        spinner.SetSelection(Math.Max(0, selected));
    }

    private void RefreshStorageSummary()
    {
        var folder = "Downloads/" + AppPreferences.GetDownloadFolder(this);
        FindViewById<TextView>(Resource.Id.storage_summary)!.Text = folder;
        FindViewById<TextView>(Resource.Id.folder_value)!.Text = folder;
    }

    private void ChangeFolder()
    {
        var editor = new EditText(this)
        {
            Text = AppPreferences.GetDownloadFolder(this),
            Hint = GetString(Resource.String.folder_dialog_title)
        };
        var dialog = new AlertDialog.Builder(this)!;
        dialog.SetTitle(Resource.String.folder_dialog_title);
        dialog.SetView(editor);
        dialog.SetPositiveButton(Resource.String.save, (_, _) =>
        {
            AppPreferences.SetDownloadFolder(this, editor.Text ?? "EasyDownload");
            RefreshStorageSummary();
            Announce(GetString(Resource.String.folder_saved, AppPreferences.GetDownloadFolder(this)));
        });
        dialog.SetNegativeButton(Resource.String.cancel, (_, _) => { });
        dialog.Show();
    }

    private void ShowFileActions(HistoryEntry entry)
    {
        var actions = new[]
        {
            GetString(Resource.String.open),
            GetString(Resource.String.share),
            GetString(Resource.String.delete_file)
        };
        var dialog = new AlertDialog.Builder(this)!;
        dialog.SetTitle(GetString(Resource.String.action_for, GetString(Resource.String.file_actions), entry.Name));
        dialog.SetItems(actions, (_, args) =>
        {
            if (args.Which == 0) OpenHistoryEntry(entry);
            else if (args.Which == 1) ShareHistoryEntry(entry);
            else ConfirmDelete(entry);
        });
        dialog.Show();
    }

    private void ConfirmDelete(HistoryEntry entry)
    {
        var dialog = new AlertDialog.Builder(this)!;
        dialog.SetTitle(Resource.String.delete_file);
        dialog.SetMessage(GetString(Resource.String.delete_file_confirm, entry.Name));
        dialog.SetPositiveButton(Resource.String.delete_file, (_, _) =>
        {
            var deleted = _coordinator?.DeleteHistoryEntry(entry) == true;
            Announce(GetString(deleted ? Resource.String.deleted : Resource.String.delete_error));
        });
        dialog.SetNegativeButton(Resource.String.cancel, (_, _) => { });
        dialog.Show();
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
            intent.SetDataAndType(global::Android.Net.Uri.Parse(entry.PublicUri),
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

    private void ShareHistoryEntry(HistoryEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.PublicUri))
            return;
        try
        {
            var intent = new Intent(Intent.ActionSend);
            intent.SetType(entry.MimeType ?? "*/*");
            intent.PutExtra(Intent.ExtraStream, global::Android.Net.Uri.Parse(entry.PublicUri));
            intent.AddFlags(ActivityFlags.GrantReadUriPermission);
            StartActivity(Intent.CreateChooser(intent, GetString(Resource.String.share)));
        }
        catch (Exception ex)
        {
            global::Android.Util.Log.Error("EasyDownload", ex.ToString());
            Announce(GetString(Resource.String.share_file_error));
        }
    }

    private void ShowTopMenu()
    {
        ShowTab(Tab.More);
        // Android 9+ announces the panel's pane title on its own.
        if (Build.VERSION.SdkInt < BuildVersionCodes.P)
            Announce(GetString(Resource.String.tab_more_description));
    }

    private void ShowAbout()
    {
        var message = $"{GetString(Resource.String.app_name)} {AppVersion.Name(this)}\n" +
                      $"{GetString(Resource.String.developer)}: فادي شحاته (Fady Shehata)\n\n" +
                      GetString(Resource.String.download_hint_full);
        ShowDialog(GetString(Resource.String.about), message);
    }

    private void ShowContact()
    {
        var labels = new[]
        {
            GetString(Resource.String.telegram),
            GetString(Resource.String.facebook),
            GetString(Resource.String.email),
            GetString(Resource.String.youtube)
        };
        var urls = new[]
        {
            "https://t.me/fady_shehata",
            "https://fb.com/fady.shehata.eg",
            "mailto:fady.shehata0@gmail.com",
            "https://www.youtube.com/@eng-fadyshehata"
        };
        var dialog = new AlertDialog.Builder(this)!;
        dialog.SetTitle(Resource.String.contact_developer);
        dialog.SetItems(labels, (_, args) => OpenUrl(urls[args.Which]));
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

    // status_text is a polite live region, so setting it is the single announcement.
    private void Announce(string message)
    {
        if (_statusText is null) return;
        _statusText.Text = "";
        _statusText.Text = message;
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

    private async Task CheckForUpdateAsync(bool announceUpToDate)
    {
        if (announceUpToDate)
            Announce(GetString(Resource.String.checking_update));
        try
        {
            _availableUpdate = await new AppUpdateService()
                .CheckAsync(this, _lifetime.Token)
                .ConfigureAwait(false);
            if (_availableUpdate is null)
            {
                if (announceUpToDate)
                    RunOnUiThread(() => Announce(GetString(Resource.String.app_up_to_date)));
                return;
            }
            RunOnUiThread(() =>
            {
                _updateButton!.Text = GetString(Resource.String.update_available);
                _updateButton.Visibility = ViewStates.Visible;
                _updateButton.ContentDescription =
                    GetString(Resource.String.update_available) + " " + _availableUpdate.Version;
                Announce(_updateButton.ContentDescription);
            });
        }
        catch (System.OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            global::Android.Util.Log.Warn("EasyDownload", $"Update check failed: {ex}");
            if (announceUpToDate)
                RunOnUiThread(() => Announce(GetString(Resource.String.update_check_failed)));
        }
    }

    private void OpenUpdate()
    {
        if (_availableUpdate is null)
        {
            _ = CheckForUpdateAsync(true);
            return;
        }
        OpenUrl(_availableUpdate.DownloadUrl);
    }

    private async Task LoadEngineVersionAsync()
    {
        try
        {
            var version = await new MediaDownloadService(this)
                .GetVersionAsync(_lifetime.Token)
                .ConfigureAwait(false);
            RunOnUiThread(() =>
                FindViewById<TextView>(Resource.Id.engine_version)!.Text =
                    GetString(Resource.String.engine_version_format, version));
        }
        catch (Exception ex)
        {
            global::Android.Util.Log.Error("EasyDownload", ex.ToString());
            RunOnUiThread(() =>
                FindViewById<TextView>(Resource.Id.engine_version)!.Text =
                    GetString(Resource.String.engine_version_error));
        }
    }

    private async Task UpdateEngineAsync()
    {
        Announce(GetString(Resource.String.engine_updating));
        try
        {
            await new MediaDownloadService(this).UpdateEngineAsync(_lifetime.Token).ConfigureAwait(false);
            RunOnUiThread(() =>
            {
                Announce(GetString(Resource.String.engine_updated));
                _ = LoadEngineVersionAsync();
            });
        }
        catch (Exception ex)
        {
            global::Android.Util.Log.Error("EasyDownload", ex.ToString());
            RunOnUiThread(() => Announce(GetString(Resource.String.engine_update_failed)));
        }
    }

    private void OpenUrl(string url)
    {
        try
        {
            StartActivity(new Intent(Intent.ActionView, global::Android.Net.Uri.Parse(url)));
        }
        catch (ActivityNotFoundException ex)
        {
            global::Android.Util.Log.Warn("EasyDownload", ex.ToString());
            Announce(GetString(Resource.String.open_link_error, url));
        }
    }

    private enum Tab
    {
        Home,
        Downloads,
        Settings,
        More
    }
}
