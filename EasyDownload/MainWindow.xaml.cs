using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using EasyDownload.Models;
using EasyDownload.Services;
using EasyDownload.Views;
using Microsoft.Win32;

namespace EasyDownload;

public partial class MainWindow : Window
{
    private readonly AppLocalization L = AppLocalization.Instance;
    private readonly DownloadService _service = new();
    private readonly UpdateService _updateService = new();
    private readonly DownloadQueue _queue;
    private readonly ObservableCollection<DownloadJob> _jobs = new();
    private readonly List<HistoryEntry> _history = new();

    // Coalesces high-frequency progress notifications before touching the UI / screen reader.
    private readonly HashSet<DownloadJob> _dirtyJobs = new();
    private bool _uiFlushScheduled;
    private readonly Dictionary<Guid, JobState> _lastJobState = new();
    private readonly Dictionary<Guid, string> _lastJobStatus = new();
    private readonly Dictionary<Guid, int> _nextMilestone = new();
    private DateTime _lastMilestoneAnnounce = DateTime.MinValue;
    private int _announceProgressStep = 10;
    private string _menuStatusName = "";
    private bool _updateCheckRunning;
    private DateTime? _lastUpdateCheckUtc;
    private string _lastKnownLatestVersion = "";
    private string _updateEtag = "";

    private static readonly (string Key, string LocKey)[] FormatOptions =
    {
        ("best", "FormatBest"),
        ("1080", "Format1080"),
        ("720", "Format720"),
        ("480", "Format480"),
        ("360", "Format360"),
        ("mp3", "FormatMp3"),
        ("m4a", "FormatM4a"),
        ("wav", "FormatWav"),
        ("audio", "FormatAudioOriginal")
    };

    private const double MinZoom = 0.7;
    private const double MaxZoom = 2.0;

    private DownloadJob? _activeJob;
    private DownloadJob? _selectedJob;
    private bool _isBusy;
    private bool _autoStart = true;
    private bool _autoOrganizeByCategory = true;
    private bool _keepHistory = true;
    private bool _checkUpdates = true;
    private bool _clipboardLinkCapture = true;
    private bool _welcomeCompleted;
    private bool _isListOpen;
    private bool _suppressSelection;
    private bool _suppressFilter;
    private bool _isUpdatingFormat;
    private bool _isDarkTheme;
    private bool _isFullScreen;
    private bool _runInBackground = true;
    private bool _allowExit;
    private bool _exitRequested;
    private bool _sessionEnding;
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private System.Windows.Forms.ContextMenuStrip? _trayMenu;
    private System.Windows.Forms.ToolStripMenuItem? _trayOpenItem;
    private System.Windows.Forms.ToolStripMenuItem? _trayExitItem;
    private WindowState _prevWindowState = WindowState.Normal;
    private WindowStyle _prevWindowStyle = WindowStyle.SingleBorderWindow;
    private ResizeMode _prevResizeMode = ResizeMode.CanResize;
    private double _zoom = 1.0;
    private string _formatKey = "best";
    private string _downloadFolder = "";
    private PlaylistMetadata? _playlistMetadata;
    private string _playlistUrl = "";
    private LinkInspectionResult? _currentInspection;
    private string? _overrideOutputFolder;
    private CancellationTokenSource? _verifyCts;
    private bool _isVerifying;
    private ICollectionView? _jobsView;
    private string _clipboardOfferUrl = "";
    private readonly HashSet<string> _clipboardUrlsAsked = new(StringComparer.Ordinal);
    private readonly HashSet<string> _clipboardHandledUrls = new(StringComparer.Ordinal);
    private string _cookiesBrowser = "none";
    private bool _skipQueueRestore;

    public ObservableCollection<DownloadJob> Jobs => _jobs;

    public MainWindow()
    {
        InitializeComponent();
        // Keep the initial window inside the available work area on small screens.
        var area = SystemParameters.WorkArea;
        if (Height > area.Height - 20) Height = Math.Max(MinHeight, area.Height - 20);
        if (Width > area.Width - 20) Width = Math.Max(MinWidth, area.Width - 20);
        DataContext = this;
        _jobsView = CollectionViewSource.GetDefaultView(_jobs);
        _jobsView.Filter = FilterJobPredicate;
        _service.Notification += OnNotification;
        _service.JobChanged += OnJobChanged;
        ErrorLogService.Instance.EntryAdded += OnErrorLogChanged;
        ErrorLogService.Instance.LogsCleared += OnErrorLogsCleared;
        _queue = new DownloadQueue(RunQueueJobAsync);
        SystemParameters.StaticPropertyChanged += SystemParameters_StaticPropertyChanged;
        Application.Current.SessionEnding += Current_SessionEnding;
    }

    private void OnErrorLogChanged(ErrorLogEntry _)
        => Dispatcher.BeginInvoke(RefreshDashboardStats);

    private void OnErrorLogsCleared()
        => Dispatcher.BeginInvoke(RefreshDashboardStats);

    private void Current_SessionEnding(object sender, SessionEndingCancelEventArgs e)
    {
        _sessionEnding = true;
        _allowExit = true;
    }

    private void OpenFile_Click(object sender, RoutedEventArgs e) => OpenFile(_selectedJob);

    private void OpenFile(DownloadJob? job)
    {
        if (job == null) return;
        if (job.State == JobState.Completed && !string.IsNullOrWhiteSpace(job.FilePath) && File.Exists(job.FilePath))
        {
            try
            {
                Process.Start(new ProcessStartInfo(job.FilePath) { UseShellExecute = true });
                return;
            }
            catch (Exception ex)
            {
                ErrorLogService.Instance.LogException(ex, "FileSystem", job.Name, job.FilePath, L["OpenFileError"]);
                AppendLog(ex.ToString());
            }
        }
        else if (job.State != JobState.Completed)
        {
            OpenFolder_Click(this, new RoutedEventArgs());
            return;
        }
        Announce(L["OpenFileError"]);
    }

    private void JobsListBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space && JobsListBox.SelectedItem is DownloadJob job)
        {
            e.Handled = true;
            OpenFile(job);
        }
        else if (e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.Control && JobsListBox.SelectedItem is DownloadJob selected)
        {
            e.Handled = true;
            RemoveJob(selected);
        }
    }

    private void RemoveJob(DownloadJob job)
    {
        if (job.State is JobState.Downloading or JobState.Resolving or JobState.Queued) return;
        _jobs.Remove(job);
        _nextMilestone.Remove(job.Id);
        _lastJobState.Remove(job.Id);
        _lastJobStatus.Remove(job.Id);
        if (_selectedJob == job) _selectedJob = null;
        UpdateTopBar();
        UpdateDownloadActions();
        RefreshDashboardStats();
        RebuildCategoryCards();
        SaveQueue();
        Announce(L["JobRemoved"]);
    }

    private void RemoveJobButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: DownloadJob job }) RemoveJob(job);
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        LoadSettings();
        LoadHistory();
        LoadQueue();
        ThemeService.Apply(_isDarkTheme);
        ApplyLanguage();
        if (!_welcomeCompleted)
            ShowWelcome();
        ApplyZoom(_zoom, announce: false);
        ShowHome(focusUrl: true);
        RefreshGlobalStatus(announce: false);
        UpdateMenuStatusName();
        Announce(L["Ready"]);
        TryOfferClipboardLink();
        EnsureTrayIcon();
        SoundService.Instance.Play(AppSoundEvent.AppOpen);
        if (_checkUpdates)
            _ = RunStartupUpdateCheckAsync();
    }

    private void Window_Activated(object sender, EventArgs e)
    {
        if (IsLoaded) TryOfferClipboardLink();
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        // Keep "asked" state to avoid nagging on every focus change; explicit Dismiss handles opt-out.
    }

    private void TryOfferClipboardLink()
    {
        if (!_clipboardLinkCapture || !IsLoaded || ClipboardBanner.Visibility == Visibility.Visible) return;
        string? text;
        try
        {
            if (!Clipboard.ContainsText()) return;
            text = Clipboard.GetText()?.Trim();
        }
        catch
        {
            return;
        }
        if (string.IsNullOrWhiteSpace(text)) return;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            // Invalid clipboard text is intentionally silent.
            return;
        }
        if (Keyboard.FocusedElement == UrlTextBox) return;
        var hash = ClipboardPolicy.Hash(text);
        if (_clipboardHandledUrls.Contains(hash) || _clipboardUrlsAsked.Contains(hash)) return;

        _clipboardOfferUrl = text;
        _clipboardUrlsAsked.Add(hash);
        ClipboardBanner.Visibility = Visibility.Visible;
        ClipboardBannerText.Text = L["ClipboardOfferText"];
        UseClipboardLinkButton.Content = L["ClipboardUseButton"];
        DismissClipboardButton.Content = L["ClipboardDismissButton"];
        AutomationProperties.SetName(ClipboardBannerText, L["ClipboardOfferText"]);
        AutomationProperties.SetName(UseClipboardLinkButton, L["ClipboardUseButton"]);
        AutomationProperties.SetName(DismissClipboardButton, L["ClipboardDismissButton"]);
        StatusText.Announce(L["ClipboardOfferText"]);
        SoundService.Instance.Play(AppSoundEvent.LinkCopied);
    }

    private void UseClipboardLinkButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_clipboardOfferUrl)) return;
        var url = _clipboardOfferUrl;
        RememberClipboardUrl(url);
        _clipboardOfferUrl = "";
        ClipboardBanner.Visibility = Visibility.Collapsed;
        ShowHome(focusUrl: false);
        UrlTextBox.Text = url;
        UrlTextBox.Focus();
        UrlTextBox.CaretIndex = UrlTextBox.Text.Length;
        StatusText.Announce(L["ClipboardLinkPlaced"]);
        SoundService.Instance.Play(AppSoundEvent.LinkPasted);
        SaveSettings();
    }

    private void DismissClipboardButton_Click(object sender, RoutedEventArgs e) => IgnoreClipboardOffer();

    private void IgnoreClipboardOffer()
    {
        if (string.IsNullOrWhiteSpace(_clipboardOfferUrl)) return;
        RememberClipboardUrl(_clipboardOfferUrl);
        _clipboardOfferUrl = "";
        ClipboardBanner.Visibility = Visibility.Collapsed;
        StatusText.Announce(L["ClipboardOfferIgnored"]);
        SaveSettings();
    }

    private void RememberClipboardUrl(string url)
    {
        var normalized = ClipboardPolicy.Normalize(_clipboardHandledUrls.Append(ClipboardPolicy.Hash(url)));
        _clipboardHandledUrls.Clear();
        foreach (var hash in normalized)
            _clipboardHandledUrls.Add(hash);
    }

    // ---------------------------------------------------------------------
    // Localization / UI state
    // ---------------------------------------------------------------------

    private void ApplyLanguage()
    {
        FlowDirection = L.IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = L["AppTitle"];
        PlaylistListBox.Items.Refresh();

        // Menu
        MenuFile.Header = L["MenuFile"];
        MenuNewDownload.Header = L["MenuNewDownload"];
        MenuSettings.Header = L["MenuSettings"];
        MenuExit.Header = L["MenuExit"];
        MenuDownloads.Header = L["MenuDownloads"];
        MenuStatus.Header = L["MenuStatus"];
        MenuDownloadList.Header = L["MenuDownloadList"];
        MenuAllDownloads.Header = L["MenuAllDownloads"];
        MenuHistory.Header = L["MenuHistory"];
        MenuErrorLog.Header = L["MenuErrorLog"];
        MenuHideToTray.Header = L["MenuHideToTray"];
        MenuView.Header = L["MenuView"];
        MenuZoomIn.Header = L["MenuZoomIn"];
        MenuZoomOut.Header = L["MenuZoomOut"];
        MenuZoomReset.Header = L["MenuZoomReset"];
        MenuTheme.Header = L["MenuTheme"];
        MenuToggleSounds.Header = L["MenuToggleSounds"];
        MenuFullscreen.Header = L["MenuFullscreen"];
        MenuHelp.Header = L["MenuHelp"];
        MenuHowTo.Header = L["MenuHowTo"];
        MenuShortcuts.Header = L["MenuShortcuts"];
        MenuCheckUpdates.Header = L["MenuCheckUpdates"];
        MenuGithub.Header = L["MenuGithub"];
        MenuLicense.Header = L["MenuLicense"];
        MenuAbout.Header = L["MenuAbout"];
        AutomationProperties.SetName(MenuGithub, L["MenuGithub"] + " — " + AppInfo.GitHubUrl);

        // Header
        HeaderTitle.Text = L["AppShortName"];
        AutomationProperties.SetName(LogoImage, L["AppShortName"]);
        HeaderTagline.Text = L["HeaderTagline"];
        HeaderVersion.Text = L.Format("VersionBadge", L["Version"]);

        // Clipboard banner
        ClipboardBannerText.Text = L["ClipboardOfferText"];
        UseClipboardLinkButton.Content = L["ClipboardUseButton"];
        DismissClipboardButton.Content = L["ClipboardDismissButton"];
        AutomationProperties.SetName(ClipboardBannerText, L["ClipboardOfferText"]);
        AutomationProperties.SetName(UseClipboardLinkButton, L["ClipboardUseButton"]);
        AutomationProperties.SetName(DismissClipboardButton, L["ClipboardDismissButton"]);

        // Home & Verification
        HomeTitle.Text = L["HomeTitle"];
        HomeSubtitle.Text = L["HomeSubtitle"];
        UrlLabel.Text = L["UrlLabel"];
        DropHint.Text = L["DropHint"];
        DropOverlayText.Text = L["DropOverlay"];
        VerifyButton.Content = L["VerifyLink"];
        VerifyingText.Text = L["VerifyingLink"];
        CancelVerifyButton.Content = L["Cancel"];
        VerifyErrorLogButton.Content = L["ViewErrorLog"];
        CategoriesSectionTitle.Text = L["CategoriesSectionTitle"];
        CategoriesSectionHint.Text = L["CategoriesSectionHint"];
        AutomationProperties.SetName(UrlTextBox, L["UrlLabel"]);
        AutomationProperties.SetHelpText(UrlTextBox, L["UrlPlaceholder"]);
        AutomationProperties.SetName(VerifyButton, L["VerifyLink"]);
        AutomationProperties.SetName(CancelVerifyButton, L["Cancel"]);
        AutomationProperties.SetName(VerifyErrorLogButton, L["ViewErrorLog"]);
        AutomationProperties.SetName(StatsErrorsButton, L["ViewErrorLog"]);
        UpdateTrayText();

        // Inspection view
        InspectTitle.Text = L["InspectTitle"];
        InspectFileNameLabel.Text = L["InspectFileNameLabel"];
        InspectCategoryLabel.Text = L["InspectCategoryLabel"];
        InspectSizeLabel.Text = L["InspectSizeLabel"];
        InspectTypeLabel.Text = L["InspectTypeLabel"];
        InspectResumeLabel.Text = L["InspectResumeLabel"];
        InspectDestinationLabel.Text = L["InspectDestinationLabel"];
        InspectChangeFolderButton.Content = L["ChangeFolder"];
        InspectBackButton.Content = L["BackToEditUrl"];
        FormatLabel.Text = L["FormatLabel"];
        FormatNote.Text = L["MediaFormatNote"];
        PlaylistFormatLabel.Text = L["FormatLabel"];
        AutomationProperties.SetName(InspectFileNameTextBox, L["InspectFileNameLabel"]);
        AutomationProperties.SetName(InspectChangeFolderButton, L["ChangeFolder"]);
        AutomationProperties.SetName(InspectBackButton, L["BackToEditUrl"]);
        AutomationProperties.SetName(FormatCombo, L["FormatLabel"]);
        AutomationProperties.SetName(PlaylistFormatCombo, L["FormatLabel"]);
        RebuildFormatCombo(_currentInspection?.AvailableVideoHeights);
        RebuildPlaylistFormatCombo();
        UpdateStartButton();
        UpdateVerifyButton();
        RefreshDashboardStats();
        RebuildCategoryCards();
        RebuildJobsFilterCombo();
        if (_currentInspection != null)
            PopulateInspectionDetails(_currentInspection);
        PlaylistTitle.Text = L["PlaylistSelectionTitle"];
        PlaylistHint.Text = L["PlaylistSelectionHint"];
        SelectAllButton.Content = L["SelectAll"];
        RangeFromLabel.Text = L["RangeFrom"];
        RangeToLabel.Text = L["RangeTo"];
        RangeButton.Content = L["ApplyRange"];
        DownloadSelectedButton.Content = L["DownloadSelected"];
        EntirePlaylistButton.Content = L["DownloadEntirePlaylist"];
        PlaylistBackButton.Content = L["BackToHome"];
        AutomationProperties.SetName(SelectAllButton, L["SelectAll"]);
        AutomationProperties.SetName(RangeButton, L["ApplyRange"]);
        AutomationProperties.SetName(DownloadSelectedButton, L["DownloadSelected"]);
        AutomationProperties.SetName(EntirePlaylistButton, L["DownloadEntirePlaylist"]);
        AutomationProperties.SetName(PlaylistBackButton, L["BackToHome"]);
        AutomationProperties.SetName(PlaylistListBox, L["PlaylistSelectionTitle"]);
        AutomationProperties.SetName(RangeFromText, L["RangeFrom"]);
        AutomationProperties.SetName(RangeToText, L["RangeTo"]);
        AutomationProperties.SetHelpText(RangeFromText, L["PlaylistSelectionHint"]);
        AutomationProperties.SetHelpText(RangeToText, L["PlaylistSelectionHint"]);

        // Download view
        StatusLabel.Text = L["StatusLabel"];
        DownloadedLabel.Text = L["DownloadedLabel"];
        RemainingLabel.Text = L["RemainingLabel"];
        SpeedLabel.Text = L["SpeedLabel"];
        ProgressLabel.Text = L["ProgressLabel"];
        AutomationProperties.SetName(DownloadProgressBar, L["ProgressLabel"]);
        PauseButton.Content = L["PauseDownload"];
        CancelButton.Content = L["CancelDownload"];
        BackHomeButton.Content = L["BackToHome"];
        OpenFolderButton.Content = L["OpenFolder"];
        OpenFileButton.Content = L["OpenFile"];
        TechnicalDetailsButton.Content = L["TechnicalDetails"];
        DownloadErrorLogButton.Content = L["ViewErrorLog"];
        EngineHelpButton.Content = L["EngineUpdate"];
        AutomationProperties.SetName(PauseButton, L["PauseDownload"]);
        AutomationProperties.SetName(ResumeButton, L["ResumeDownload"]);
        AutomationProperties.SetName(CancelButton, L["CancelDownload"]);
        AutomationProperties.SetName(BackHomeButton, L["BackToHome"]);
        AutomationProperties.SetName(OpenFolderButton, L["OpenFolder"]);
        AutomationProperties.SetName(OpenFileButton, L["OpenFile"]);
        AutomationProperties.SetName(TechnicalDetailsButton, L["TechnicalDetails"]);
        AutomationProperties.SetName(DownloadErrorLogButton, L["ViewErrorLog"]);
        AutomationProperties.SetName(EngineHelpButton, L["EngineUpdate"]);
        UpdateDownloadActions();

        // List panel
        ListHeader.Text = L["ListHeader"];
        ListHint.Text = L["ListArrowHint"];
        ListCloseButton.Content = "";
        AutomationProperties.SetName(ListCloseButton, L["CloseList"]);
        AutomationProperties.SetName(JobsListBox, L["ListHeader"]);
        AutomationProperties.SetHelpText(JobsListBox, L["ListArrowHint"]);
        UpdateTopBar();

        // Status bar
        StatusHint.Text = L["ShortcutHint"];
        AutomationProperties.SetName(MenuStatus, L["MenuStatus"]);
        _menuStatusName = "";
        UpdateMenuStatusName();
        RefreshGlobalStatus(announce: false);

        RefreshListItemsLanguage();
    }

    private static string FormatLocKey(string? key)
    {
        foreach (var option in FormatOptions)
            if (option.Key == key) return option.LocKey;
        return "FormatBest";
    }

    private void RebuildFormatCombo(IReadOnlyList<int>? availableHeights = null)
    {
        _isUpdatingFormat = true;
        FormatCombo.Items.Clear();
        ComboBoxItem? selected = null;
        foreach (var (key, locKey) in FormatOptions)
        {
            if (availableHeights is { Count: > 0 } && int.TryParse(key, out var targetHeight))
            {
                if (!availableHeights.Any(h => h >= targetHeight - 20))
                    continue;
            }
            var item = new ComboBoxItem { Content = L[locKey], Tag = key };
            AutomationProperties.SetName(item, L[locKey]);
            FormatCombo.Items.Add(item);
            if (key == _formatKey) selected = item;
        }
        FormatCombo.SelectedItem = selected ?? FormatCombo.Items[0];
        if (FormatCombo.SelectedItem is ComboBoxItem selItem && selItem.Tag is string selKey)
            _formatKey = selKey;
        _isUpdatingFormat = false;
    }

    private void RebuildPlaylistFormatCombo()
    {
        _isUpdatingFormat = true;
        PlaylistFormatCombo.Items.Clear();
        ComboBoxItem? selected = null;
        foreach (var (key, locKey) in FormatOptions)
        {
            var item = new ComboBoxItem { Content = L[locKey], Tag = key };
            AutomationProperties.SetName(item, L[locKey]);
            PlaylistFormatCombo.Items.Add(item);
            if (key == _formatKey) selected = item;
        }
        PlaylistFormatCombo.SelectedItem = selected ?? PlaylistFormatCombo.Items[0];
        _isUpdatingFormat = false;
        UpdatePlaylistDestinationPreview();
    }

    private void FormatCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingFormat) return;
        if (FormatCombo.SelectedItem is ComboBoxItem { Tag: string key })
        {
            _formatKey = key;
            SaveSettings();
            if (_currentInspection is { IsMedia: true })
                UpdateInspectionDestinationPreview(_currentInspection);
        }
    }

    private void PlaylistFormatCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingFormat) return;
        if (PlaylistFormatCombo.SelectedItem is ComboBoxItem { Tag: string key })
        {
            _formatKey = key;
            SaveSettings();
            UpdatePlaylistDestinationPreview();
        }
    }

    private void UpdatePlaylistDestinationPreview()
    {
        var category = FileCategorizer.CategoryFromMediaFormat(_formatKey);
        var target = FileCategorizer.ResolveTargetFolder(_downloadFolder, category, L.Language, _autoOrganizeByCategory);
        var exists = Directory.Exists(target);
        var note = exists ? L["InspectFolderExists"] : L["InspectFolderWillCreate"];
        PlaylistDestinationText.Text = $"{L["InspectDestinationLabel"]} {target} — {note}";
    }

    private void RebuildJobsFilterCombo()
    {
        var prevTag = (JobsFilterCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "all";
        _suppressFilter = true;
        JobsFilterCombo.Items.Clear();
        var items = new List<(string Tag, string Text)>
        {
            ("all", L["FilterAll"]),
            ("active", L["FilterActive"]),
            ("completed", L["FilterCompleted"]),
            ("failed", L["FilterFailed"])
        };
        foreach (var cat in FileCategorizer.AllCategories)
            items.Add(("cat:" + cat, $"{FileCategorizer.GetIcon(cat)} {L[FileCategorizer.GetLocalizationKey(cat)]}"));

        ComboBoxItem? match = null;
        foreach (var (tag, text) in items)
        {
            var item = new ComboBoxItem { Content = text, Tag = tag };
            AutomationProperties.SetName(item, text);
            JobsFilterCombo.Items.Add(item);
            if (tag == prevTag) match = item;
        }
        JobsFilterCombo.SelectedItem = match ?? JobsFilterCombo.Items[0];
        _suppressFilter = false;
        AutomationProperties.SetName(JobsFilterCombo, L["FilterLabel"]);
    }

    private void JobsFilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressFilter) return;
        _jobsView?.Refresh();
    }

    private bool FilterJobPredicate(object item)
    {
        if (item is not DownloadJob job) return false;
        var tag = (JobsFilterCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "all";
        if (tag == "all") return true;
        if (tag == "active") return job.State is JobState.Queued or JobState.Resolving or JobState.Downloading or JobState.Paused;
        if (tag == "completed") return job.State == JobState.Completed;
        if (tag == "failed") return job.State == JobState.Failed;
        if (tag.StartsWith("cat:", StringComparison.Ordinal) &&
            Enum.TryParse<FileCategory>(tag[4..], out var cat))
            return job.Category == cat;
        return true;
    }

    private void RefreshDashboardStats()
    {
        var active = _jobs.Count(j => j.State is JobState.Downloading or JobState.Resolving or JobState.Queued);
        var completed = _jobs.Count(j => j.State == JobState.Completed) +
                        _history.Count(h => (h.StatusKey == "done" || string.Equals(h.Status, L["StatusDone"], StringComparison.Ordinal)) && _jobs.All(j => j.Url != h.Url));
        var errors = ErrorLogService.Instance.ErrorCount;

        StatsActiveText.Text = L.Format("StatsActive", active);
        StatsCompletedText.Text = L.Format("StatsCompleted", completed);
        StatsErrorsButton.Content = L.Format("StatsErrors", errors);
        StatsErrorsButton.SetResourceReference(Control.ForegroundProperty, errors > 0 ? "DangerBrush" : "TextBrush");
        AutomationProperties.SetName(StatsErrorsButton, L.Format("StatsErrors", errors));
        if (StatsCompletedButton != null)
        {
            AutomationProperties.SetName(StatsCompletedButton, L.Format("StatsCompleted", completed));
            AutomationProperties.SetHelpText(StatsCompletedButton, L["MenuAllDownloads"]);
        }
    }

    private void RebuildCategoryCards()
    {
        CategoriesPanel.Children.Clear();
        foreach (var cat in FileCategorizer.AllCategories)
        {
            var catName = L[FileCategorizer.GetLocalizationKey(cat)];
            var icon = FileCategorizer.GetIcon(cat);
            var folderName = FileCategorizer.GetFolderName(cat, L.Language);
            var count = _jobs.Count(j => j.Category == cat) +
                        _history.Count(h => string.Equals(h.Category, cat.ToString(), StringComparison.OrdinalIgnoreCase) &&
                                            _jobs.All(j => j.Url != h.Url));

            var stack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(new TextBlock
            {
                Text = icon,
                FontSize = 16,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            textStack.Children.Add(new TextBlock
            {
                Text = catName,
                FontWeight = FontWeights.SemiBold,
                FontSize = 13
            });
            textStack.Children.Add(new TextBlock
            {
                Text = _autoOrganizeByCategory ? folderName + (count > 0 ? $" · {L.Format("CategoryItemCount", count)}" : "") : L.Format("CategoryItemCount", count),
                FontSize = 11,
                Opacity = 0.75
            });
            stack.Children.Add(textStack);

            var capturedCat = cat;
            var btn = new Button
            {
                Content = stack,
                Style = (Style)FindResource("SecondaryButton"),
                MinWidth = 122,
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(4),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                ToolTip = L.Format("CategoryFolderTooltip", catName)
            };
            AutomationProperties.SetName(btn, $"{catName} — {L.Format("CategoryFolderTooltip", catName)}");
            btn.Click += (_, _) => OpenCategoryFolder(capturedCat);
            CategoriesPanel.Children.Add(btn);
        }
    }

    private void OpenCategoryFolder(FileCategory category)
    {
        EnsureDownloadFolder();
        var catName = L[FileCategorizer.GetLocalizationKey(category)];
        try
        {
            var folder = FileCategorizer.EnsureTargetFolder(_downloadFolder, category, L.Language, _autoOrganizeByCategory, out _);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
            Announce(L.Format("CategoryFolderOpened", catName));
        }
        catch (Exception ex)
        {
            ErrorLogService.Instance.LogException(ex, "FileSystem", catName, _downloadFolder, L["OpenFolderError"]);
            Announce(L["OpenFolderError"]);
        }
    }

    private void RefreshListItemsLanguage()
    {
        foreach (var job in _jobs)
        {
            job.CategoryLabel = L[FileCategorizer.GetLocalizationKey(job.Category)];
            job.FormatLabel = job.IsDirectFile
                ? (string.IsNullOrWhiteSpace(Path.GetExtension(job.Name)) ? "" : Path.GetExtension(job.Name).TrimStart('.').ToUpperInvariant())
                : L[FormatLocKey(job.FormatKey)];
            if (job.State == JobState.Queued) job.Status = L["StatusQueued"];
            else if (job.State == JobState.Resolving) job.Status = L["StatusResolving"];
            else if (job.State == JobState.Paused) job.Status = L["StatusPaused"];
            else if (job.State == JobState.Completed) job.Status = L["StatusDone"];
            else if (job.State == JobState.Canceled) job.Status = L["StatusCanceled"];
            else if (job.State == JobState.Failed)
            {
                var friendly = string.IsNullOrWhiteSpace(job.TechnicalError)
                    ? job.Error
                    : ErrorTranslator.Translate(job.TechnicalError, L);
                if (!string.IsNullOrWhiteSpace(friendly))
                {
                    job.Error = friendly;
                    job.Status = L["StatusFailed"] + ": " + friendly;
                }
                else
                {
                    job.Status = L["StatusFailed"];
                }
            }
            else if (job.State == JobState.Downloading) job.Status = L["StatusDownloading"] + " " + job.ProgressText;
        }
    }

    private void UpdateVerifyButton()
    {
        var hasText = !string.IsNullOrWhiteSpace(UrlTextBox.Text);
        VerifyButton.Content = L["VerifyLink"];
        VerifyButton.IsEnabled = hasText && !_isVerifying;
        AutomationProperties.SetName(VerifyButton, L["VerifyLink"]);
    }

    private void UpdateStartButton()
    {
        StartButton.Content = _autoStart ? L["StartDownload"] : L["AddToList"];
        StartButton.IsEnabled = _currentInspection != null;
        AutomationProperties.SetName(StartButton, StartButton.Content?.ToString() ?? L["StartDownload"]);
    }

    private void UpdateTopBar()
    {
        var hasJobs = _jobs.Count > 0;
        TopBar.Visibility = hasJobs ? Visibility.Visible : Visibility.Collapsed;
        ToggleListButton.Content = L.Format("DownloadListCount", _jobs.Count);
        AutomationProperties.SetName(ToggleListButton, L.Format("DownloadListCount", _jobs.Count) + "، " +
            (_isListOpen ? L["HideList"] : L["ShowList"]));
        ListPanel.Visibility = (hasJobs && _isListOpen) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowHome(bool focusUrl = true)
    {
        HomeView.Visibility = Visibility.Visible;
        InspectionView.Visibility = Visibility.Collapsed;
        DownloadView.Visibility = Visibility.Collapsed;
        PlaylistView.Visibility = Visibility.Collapsed;
        RefreshDashboardStats();
        RebuildCategoryCards();
        if (focusUrl) UrlTextBox.Focus();
    }

    private void ShowInspection(LinkInspectionResult result)
    {
        _currentInspection = result;
        _overrideOutputFolder = null;
        HomeView.Visibility = Visibility.Collapsed;
        DownloadView.Visibility = Visibility.Collapsed;
        PlaylistView.Visibility = Visibility.Collapsed;
        InspectionView.Visibility = Visibility.Visible;
        PopulateInspectionDetails(result);
        UpdateStartButton();
        if (result.IsMedia) FormatCombo.Focus();
        else StartButton.Focus();
    }

    private void ShowDownload(DownloadJob job, bool focusAction = false)
    {
        _selectedJob = job;
        DownloadView.DataContext = job;
        HomeView.Visibility = Visibility.Collapsed;
        InspectionView.Visibility = Visibility.Collapsed;
        DownloadView.Visibility = Visibility.Visible;
        PlaylistView.Visibility = Visibility.Collapsed;
        UpdateDownloadActions();
        if (focusAction)
        {
            if (PauseButton.Visibility == Visibility.Visible) PauseButton.Focus();
            else if (BackHomeButton.Visibility == Visibility.Visible) BackHomeButton.Focus();
        }
    }

    private void UpdateDownloadActions()
    {
        if (_selectedJob == null)
        {
            PauseButton.Visibility = Visibility.Collapsed;
            ResumeButton.Visibility = Visibility.Collapsed;
            CancelButton.Visibility = Visibility.Collapsed;
            OpenFolderButton.Visibility = Visibility.Collapsed;
            OpenFileButton.Visibility = Visibility.Collapsed;
            BackHomeButton.Visibility = Visibility.Collapsed;
            return;
        }

        var state = _selectedJob.State;
        PauseButton.Visibility = (state == JobState.Downloading || state == JobState.Resolving) ? Visibility.Visible : Visibility.Collapsed;
        PauseButton.IsEnabled = state == JobState.Downloading || state == JobState.Resolving;

        var showResume = state == JobState.Paused || state == JobState.Failed || state == JobState.Canceled || (state == JobState.Queued && !_isBusy);
        ResumeButton.Visibility = showResume ? Visibility.Visible : Visibility.Collapsed;
        ResumeButton.Content = state == JobState.Queued ? L["StartDownload"] : (state == JobState.Failed ? L["Retry"] : L["ResumeDownload"]);
        AutomationProperties.SetName(ResumeButton, ResumeButton.Content?.ToString() ?? L["ResumeDownload"]);

        CancelButton.Visibility = (state == JobState.Downloading || state == JobState.Resolving || state == JobState.Paused || state == JobState.Queued) ? Visibility.Visible : Visibility.Collapsed;
        OpenFolderButton.Visibility = state == JobState.Completed ? Visibility.Visible : Visibility.Collapsed;
        OpenFileButton.Visibility = state == JobState.Completed && File.Exists(_selectedJob.FilePath) ? Visibility.Visible : Visibility.Collapsed;
        BackHomeButton.Visibility = Visibility.Visible;
        TechnicalDetailsButton.Visibility = state == JobState.Failed && !string.IsNullOrWhiteSpace(_selectedJob.TechnicalError)
            ? Visibility.Visible : Visibility.Collapsed;
        DownloadErrorLogButton.Visibility = state == JobState.Failed ? Visibility.Visible : Visibility.Collapsed;
        EngineHelpButton.Visibility = state == JobState.Failed &&
            ErrorTranslator.Translate(_selectedJob.TechnicalError, L) == L["ErrorBotCheck"]
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private void EngineHelpButton_Click(object sender, RoutedEventArgs e) => OpenSettings();

    private void SetListVisible(bool visible)
    {
        _isListOpen = visible;
        UpdateTopBar();
        if (visible)
        {
            FocusJobItem();
        }

    }

    private void TechnicalDetailsButton_Click(object sender, RoutedEventArgs e)
    {
        var job = _selectedJob;
        if (job == null || string.IsNullOrWhiteSpace(job.TechnicalError)) return;
        var window = new Views.TechnicalDetailsWindow(job.TechnicalError) { Owner = this };
        window.ShowDialog();
    }

    /// <summary>
    /// Puts keyboard focus on the selected list row (not just the ListBox) so Up/Down arrows
    /// move between downloads immediately and the screen reader announces each row.
    /// </summary>
    private void FocusJobItem(DownloadJob? job = null)
    {
        job ??= JobsListBox.SelectedItem as DownloadJob ?? _jobs.LastOrDefault();
        if (job != null)
        {
            JobsListBox.SelectedItem = job;
            JobsListBox.ScrollIntoView(job);
            JobsListBox.UpdateLayout();
            if (JobsListBox.ItemContainerGenerator.ContainerFromItem(job) is ListBoxItem item)
            {
                item.Focus();
                return;
            }
        }
        JobsListBox.Focus();
    }

    // ---------------------------------------------------------------------
    // Download workflow
    // ---------------------------------------------------------------------

    private void UrlTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        VerifyErrorPanel.Visibility = Visibility.Collapsed;
        UpdateVerifyButton();
    }

    private async void UrlTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await VerifyLinkFromInputAsync();
        }
    }

    private async void VerifyButton_Click(object sender, RoutedEventArgs e) => await VerifyLinkFromInputAsync();

    private void CancelVerifyButton_Click(object sender, RoutedEventArgs e)
    {
        try { _verifyCts?.Cancel(); } catch { }
    }

    private async Task VerifyLinkFromInputAsync()
    {
        if (_isVerifying) return;
        var url = UrlTextBox.Text.Trim();
        VerifyErrorPanel.Visibility = Visibility.Collapsed;

        if (string.IsNullOrWhiteSpace(url))
        {
            Announce(L["UrlEmpty"]);
            UrlTextBox.Focus();
            return;
        }
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            Announce(L["InvalidUrl"]);
            VerifyErrorText.Text = L["InvalidUrl"];
            VerifyErrorPanel.Visibility = Visibility.Visible;
            ErrorLogService.Instance.LogWarning("Verify", url, L["InvalidUrl"], "Invalid URL scheme or syntax.", url);
            UrlTextBox.Focus();
            return;
        }

        EnsureDownloadFolder();
        _isVerifying = true;
        _verifyCts?.Cancel();
        _verifyCts?.Dispose();
        _verifyCts = new CancellationTokenSource();
        VerifyingPanel.Visibility = Visibility.Visible;
        UpdateVerifyButton();
        Announce(L["VerifyingLink"]);

        try
        {
            var result = await _service.InspectLinkAsync(uri.AbsoluteUri, _cookiesBrowser, _verifyCts.Token);
            if (!IsLoaded) return;

            if (result.IsPlaylist && result.Playlist != null)
            {
                UrlTextBox.Clear();
                ShowPlaylistSelection(uri.AbsoluteUri, result.Playlist);
                return;
            }

            ShowInspection(result);
            SoundService.Instance.Play(AppSoundEvent.LinkVerified);
            var sizeText = FormatInspectionSize(result);
            var cat = GetEffectiveCategory(result);
            var catName = L[FileCategorizer.GetLocalizationKey(cat)];
            var dest = GetEffectiveDestinationFolder(cat);
            Announce(L.Format("InspectReadyAnnounce", result.DisplayName, catName, sizeText, dest));
        }
        catch (OperationCanceledException)
        {
            if (IsLoaded) Announce(L["InspectCanceled"]);
        }
        catch (Exception ex)
        {
            var friendly = ErrorTranslator.Translate(ex.Message, L);
            VerifyErrorText.Text = L.Format("InspectFailed", friendly);
            VerifyErrorPanel.Visibility = Visibility.Visible;
            ErrorLogService.Instance.LogError("Verify", uri.Host, friendly, ex.ToString(), uri.AbsoluteUri);
            Announce(L.Format("InspectFailed", friendly));
        }
        finally
        {
            _isVerifying = false;
            VerifyingPanel.Visibility = Visibility.Collapsed;
            UpdateVerifyButton();
        }
    }

    private FileCategory GetEffectiveCategory(LinkInspectionResult result)
    {
        if (result.IsMedia)
            return FileCategorizer.CategoryFromMediaFormat(_formatKey);
        var editedName = InspectFileNameTextBox.Text.Trim();
        var nameForCat = !string.IsNullOrWhiteSpace(editedName) ? editedName : result.DisplayName;
        return FileCategorizer.Categorize(nameForCat, result.MimeType);
    }

    private string GetEffectiveDestinationFolder(FileCategory category)
    {
        if (!string.IsNullOrWhiteSpace(_overrideOutputFolder))
            return _overrideOutputFolder;
        return FileCategorizer.ResolveTargetFolder(_downloadFolder, category, L.Language, _autoOrganizeByCategory);
    }

    private string FormatInspectionSize(LinkInspectionResult result)
    {
        var parts = new List<string>();
        if (result.FileSizeBytes is long size && size > 0)
            parts.Add(DownloadService.FormatBytes(size));
        if (result.DurationSeconds is double dur && dur > 0)
            parts.Add(TimeSpan.FromSeconds(dur).ToString(dur >= 3600 ? @"h\:mm\:ss" : @"m\:ss"));
        return parts.Count > 0 ? string.Join(" · ", parts) : L["Unknown"];
    }

    private void PopulateInspectionDetails(LinkInspectionResult result)
    {
        InspectUrlText.Text = result.Uri.AbsoluteUri;
        InspectFileNameTextBox.Text = result.DisplayName;
        InspectFileNameTextBox.IsReadOnly = !result.IsDirectFile;
        InspectSizeValue.Text = FormatInspectionSize(result);

        var typeParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(result.Extension))
            typeParts.Add(result.Extension.TrimStart('.').ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(result.MimeType))
            typeParts.Add(result.MimeType);
        else if (!string.IsNullOrWhiteSpace(result.SourceHost))
            typeParts.Add(result.SourceHost);
        InspectTypeValue.Text = typeParts.Count > 0 ? string.Join(" · ", typeParts) : result.SourceHost;

        InspectResumeValue.Text = result.SupportsResume switch
        {
            true => L["InspectResumeYes"],
            false => L["InspectResumeNo"],
            null => L["Unknown"]
        };

        if (!string.IsNullOrWhiteSpace(result.Warning))
        {
            InspectWarningText.Text = L["InspectWarningLabel"] + " (" + result.Warning + ")";
            InspectWarningBanner.Visibility = Visibility.Visible;
        }
        else
        {
            InspectWarningBanner.Visibility = Visibility.Collapsed;
        }

        if (result.IsMedia)
        {
            InspectDirectNoteBorder.Visibility = Visibility.Collapsed;
            InspectFormatPanel.Visibility = Visibility.Visible;
            RebuildFormatCombo(result.AvailableVideoHeights);
            if (result.AvailableVideoHeights.Count > 0)
            {
                var heightsText = string.Join(", ", result.AvailableVideoHeights.Distinct().OrderByDescending(h => h).Take(5).Select(h => $"{h}p"));
                FormatNote.Text = L["MediaFormatNote"] + " " + L.Format("MediaFormatsDetected", heightsText);
            }
            else
            {
                FormatNote.Text = L["MediaFormatNote"];
            }
        }
        else
        {
            InspectFormatPanel.Visibility = Visibility.Collapsed;
            InspectDirectNoteBorder.Visibility = Visibility.Visible;
            InspectDirectNoteText.Text = !string.IsNullOrWhiteSpace(result.Extension)
                ? L.Format("DirectFileNote", result.Extension.TrimStart('.').ToUpperInvariant())
                : L["DirectFileNoteNoExt"];
        }

        UpdateInspectionDestinationPreview(result);
    }

    private void UpdateInspectionDestinationPreview(LinkInspectionResult result)
    {
        var category = GetEffectiveCategory(result);
        var catName = L[FileCategorizer.GetLocalizationKey(category)];
        InspectCategoryIcon.Text = FileCategorizer.GetIcon(category);
        InspectCategoryBadge.Text = catName;
        InspectCategoryValue.Text = catName;

        var dest = GetEffectiveDestinationFolder(category);
        InspectDestinationPath.Text = dest;
        if (!string.IsNullOrWhiteSpace(_overrideOutputFolder))
        {
            InspectDestinationStatus.Text = L["InspectFolderCustom"];
            InspectDestinationStatus.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        }
        else if (Directory.Exists(dest))
        {
            InspectDestinationStatus.Text = L["InspectFolderExists"];
            InspectDestinationStatus.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        }
        else
        {
            InspectDestinationStatus.Text = L["InspectFolderWillCreate"];
            InspectDestinationStatus.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
        }
    }

    private void InspectFileNameTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_currentInspection is { IsDirectFile: true })
            UpdateInspectionDestinationPreview(_currentInspection);
    }

    private void InspectChangeFolderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentInspection == null) return;
        var current = GetEffectiveDestinationFolder(GetEffectiveCategory(_currentInspection));
        var dialog = new OpenFolderDialog
        {
            Title = L["InspectDestinationLabel"],
            InitialDirectory = Directory.Exists(current)
                ? current
                : (Directory.Exists(_downloadFolder) ? _downloadFolder : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))
        };
        if (dialog.ShowDialog(this) == true)
        {
            _overrideOutputFolder = dialog.FolderName;
            UpdateInspectionDestinationPreview(_currentInspection);
        }
    }

    private void InspectBackButton_Click(object sender, RoutedEventArgs e)
    {
        _currentInspection = null;
        _overrideOutputFolder = null;
        ShowHome(focusUrl: true);
    }

    private void StartButton_Click(object sender, RoutedEventArgs e)
    {
        var inspection = _currentInspection;
        if (inspection == null)
        {
            ShowHome(focusUrl: true);
            return;
        }

        if (inspection.IsMedia && _formatKey is "mp3" or "m4a" or "wav" && Tools.FindFfmpeg() == null)
        {
            Announce(L["FormatRequiredFfmpeg"]);
            MessageBox.Show(this, L["FormatRequiredFfmpeg"], L["AppTitle"], MessageBoxButton.OK, MessageBoxImage.Warning);
            FormatCombo.Focus();
            return;
        }

        EnsureDownloadFolder();
        var category = GetEffectiveCategory(inspection);
        string targetFolder;
        try
        {
            if (!string.IsNullOrWhiteSpace(_overrideOutputFolder))
            {
                Directory.CreateDirectory(_overrideOutputFolder);
                targetFolder = _overrideOutputFolder;
            }
            else
            {
                targetFolder = FileCategorizer.EnsureTargetFolder(_downloadFolder, category, L.Language, _autoOrganizeByCategory, out _);
            }
        }
        catch (Exception ex)
        {
            var friendly = ErrorTranslator.Translate(ex.Message, L);
            ErrorLogService.Instance.LogException(ex, "FileSystem", inspection.DisplayName, inspection.Uri.AbsoluteUri, friendly);
            Announce(friendly);
            MessageBox.Show(this, friendly, L["AppTitle"], MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var customName = inspection.IsDirectFile ? InspectFileNameTextBox.Text.Trim() : "";
        var displayName = !string.IsNullOrWhiteSpace(customName) ? customName : inspection.DisplayName;
        var extLabel = !string.IsNullOrWhiteSpace(inspection.Extension) ? inspection.Extension.TrimStart('.').ToUpperInvariant() : "";

        _currentInspection = null;
        _overrideOutputFolder = null;
        AddDownloadJob(
            inspection.Uri,
            playlistMode: false,
            playlistItems: "",
            name: displayName,
            category: category,
            outputFolder: targetFolder,
            isDirectFile: inspection.IsDirectFile,
            customFileName: customName,
            formatLabelOverride: inspection.IsDirectFile ? extLabel : null,
            detectedMime: inspection.MimeType,
            expectedBytes: inspection.FileSizeBytes);
    }

    private void AddDownloadJob(
        Uri uri,
        bool playlistMode,
        string playlistItems = "",
        string? name = null,
        FileCategory? category = null,
        string? outputFolder = null,
        bool isDirectFile = false,
        string customFileName = "",
        string? formatLabelOverride = null,
        string detectedMime = "",
        long? expectedBytes = null)
    {
        EnsureDownloadFolder();
        var resolvedCategory = category ?? (playlistMode
            ? FileCategorizer.CategoryFromMediaFormat(_formatKey)
            : FileCategorizer.Categorize(name ?? uri.LocalPath, detectedMime));

        var resolvedFolder = outputFolder;
        if (string.IsNullOrWhiteSpace(resolvedFolder))
        {
            try
            {
                resolvedFolder = FileCategorizer.EnsureTargetFolder(_downloadFolder, resolvedCategory, L.Language, _autoOrganizeByCategory, out _);
            }
            catch (Exception ex)
            {
                resolvedFolder = _downloadFolder;
                ErrorLogService.Instance.LogException(ex, "FileSystem", name ?? uri.Host, uri.AbsoluteUri, L["ErrorFolderAccess"]);
            }
        }

        var job = new DownloadJob
        {
            Url = uri.AbsoluteUri,
            Name = string.IsNullOrWhiteSpace(name) ? uri.Host : name,
            OutputFolder = resolvedFolder,
            State = JobState.Queued,
            Status = L["StatusQueued"],
            ProgressText = "0%",
            DownloadedText = "0 B",
            RemainingText = "",
            SpeedText = "",
            Progress = 0,
            FormatKey = _formatKey,
            FormatLabel = formatLabelOverride ?? L[FormatLocKey(_formatKey)],
            Category = resolvedCategory,
            CategoryLabel = L[FileCategorizer.GetLocalizationKey(resolvedCategory)],
            IsDirectFile = isDirectFile,
            CustomFileName = customFileName,
            DetectedMime = detectedMime,
            ExpectedBytes = expectedBytes,
            CookiesBrowser = _cookiesBrowser,
            PlaylistMode = playlistMode,
            PlaylistItems = playlistItems
        };
        _jobs.Add(job);
        _nextMilestone[job.Id] = AnnouncementPolicy.NextMilestone(0, _announceProgressStep == 0 ? 100 : _announceProgressStep);
        _lastJobState[job.Id] = JobState.Queued;
        _suppressSelection = true;
        JobsListBox.SelectedItem = job;
        _suppressSelection = false;
        UrlTextBox.Clear();
        ShowDownload(job, focusAction: true);
        _isListOpen = true;
        UpdateTopBar();
        RefreshDashboardStats();
        RebuildCategoryCards();
        AppendLog(L["Added"] + " " + job.Url);
        StatusText.Announce(L["Added"]);
        if (_autoStart) _ = ProcessQueueAsync();
        else
        {
            UpdateDownloadActions();
            _ = WatchForStalledQueueAsync(job.Id);
        }
    }

    private async Task WatchForStalledQueueAsync(Guid jobId)
    {
        await Task.Delay(TimeSpan.FromSeconds(5)).ConfigureAwait(true);
        if (!_isBusy && _jobs.Any(job => job.Id == jobId && job.State == JobState.Queued))
            StatusText.Announce(L["QueueStalled"]);
    }

    private void ShowPlaylistSelection(string url, PlaylistMetadata metadata)
    {
        _playlistUrl = url;
        _playlistMetadata = metadata;
        HomeView.Visibility = Visibility.Collapsed;
        InspectionView.Visibility = Visibility.Collapsed;
        DownloadView.Visibility = Visibility.Collapsed;
        PlaylistView.Visibility = Visibility.Visible;
        PlaylistTitle.Text = metadata.Name;
        PlaylistCount.Text = L.Format("PlaylistVideoCount", metadata.VideoCount);
        PlaylistListBox.ItemsSource = metadata.Entries;
        RebuildPlaylistFormatCombo();
        RangeFromText.Clear();
        RangeToText.Clear();
        foreach (var entry in metadata.Entries) entry.IsSelected = false;
        UpdatePlaylistSelection();
        PlaylistListBox.UpdateLayout();
        PlaylistListBox.Focus();
        Announce(L.Format("PlaylistReadyAnnounce", metadata.Name, metadata.VideoCount));
    }

    private void UpdatePlaylistSelection()
    {
        var count = _playlistMetadata?.Entries.Count(e => e.IsSelected) ?? 0;
        SelectedCountText.Text = L.Format("PlaylistSelectedCount", count);
        DownloadSelectedButton.IsEnabled = count > 0;
        AutomationProperties.SetName(DownloadSelectedButton, L.Format("DownloadSelectedCount", count));
    }

    private void PlaylistListBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_playlistMetadata == null) return;
        if (e.Key == Key.Space && PlaylistListBox.SelectedItem is PlaylistEntry entry)
        {
            e.Handled = true;
            entry.IsSelected = !entry.IsSelected;
            UpdatePlaylistSelection();
            Announce(L.Format("PlaylistItemToggled", entry.Number, _playlistMetadata.VideoCount,
                entry.Name, entry.DurationText, entry.IsSelected ? L["Selected"] : L["NotSelected"]));
            return;
        }
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control) return;
        if (e.Key == Key.A)
        {
            e.Handled = true;
            foreach (var item in _playlistMetadata.Entries) item.IsSelected = !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            UpdatePlaylistSelection();
            Announce(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)
                ? L.Format("PlaylistSelectedCount", 0)
                : L.Format("PlaylistAllSelected", _playlistMetadata.VideoCount));
        }
    }

    private void PlaylistListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_playlistMetadata == null) return;
        UpdatePlaylistSelection();
        if (PlaylistListBox.SelectedItem is PlaylistEntry current)
            Announce(L.Format("PlaylistItemAnnounce", current.Number, _playlistMetadata.VideoCount, current.Name, current.DurationText));
    }

    private void SelectAllButton_Click(object sender, RoutedEventArgs e)
    {
        if (_playlistMetadata == null) return;
        foreach (var entry in _playlistMetadata.Entries)
            entry.IsSelected = true;
        UpdatePlaylistSelection();
        Announce(L.Format("PlaylistAllSelected", _playlistMetadata.VideoCount));
    }

    private void RangeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_playlistMetadata == null) return;
        if (!int.TryParse(RangeFromText.Text, out var from) || !int.TryParse(RangeToText.Text, out var to) ||
            from < 1 || to < from || to > _playlistMetadata.VideoCount)
        {
            Announce(L["PlaylistRangeInvalid"]);
            RangeFromText.Focus();
            return;
        }
        foreach (var entry in _playlistMetadata.Entries.Where(x => x.Number >= from && x.Number <= to))
            entry.IsSelected = true;
        UpdatePlaylistSelection();
        Announce(L.Format("PlaylistRangeSelected", from, to));
    }

    private bool EnsureFfmpegForSelectedFormat()
    {
        if (_formatKey is "mp3" or "m4a" or "wav" && Tools.FindFfmpeg() == null)
        {
            Announce(L["FormatRequiredFfmpeg"]);
            MessageBox.Show(this, L["FormatRequiredFfmpeg"], L["AppTitle"], MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        return true;
    }

    private void DownloadSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (_playlistMetadata == null || !Uri.TryCreate(_playlistUrl, UriKind.Absolute, out var uri)) return;
        if (!EnsureFfmpegForSelectedFormat()) { PlaylistFormatCombo.Focus(); return; }
        var items = PlaylistMetadata.BuildPlaylistItems(_playlistMetadata.Entries);
        if (string.IsNullOrWhiteSpace(items)) return;
        AddDownloadJob(uri, playlistMode: true, playlistItems: items, name: _playlistMetadata.Name);
    }

    private void EntirePlaylistButton_Click(object sender, RoutedEventArgs e)
    {
        if (_playlistMetadata == null || !Uri.TryCreate(_playlistUrl, UriKind.Absolute, out var uri)) return;
        if (!EnsureFfmpegForSelectedFormat()) { PlaylistFormatCombo.Focus(); return; }
        var bytes = _playlistMetadata.EstimateSizeBytes(_formatKey);
        var size = FormatEstimatedSize(bytes);
        var answer = MessageBox.Show(this, L.Format("ConfirmEntirePlaylist", _playlistMetadata.VideoCount, size, _playlistMetadata.KnownDurationCount),
            L["DownloadEntirePlaylist"], MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes)
            AddDownloadJob(uri, playlistMode: true, name: _playlistMetadata.Name);
    }

    private static string FormatEstimatedSize(long bytes)
    {
        if (bytes <= 0) return AppLocalization.Instance["PlaylistSizeUnknown"];
        return $"{bytes / 1_000_000.0:0.0} MB";
    }

    private void PlaylistBackButton_Click(object sender, RoutedEventArgs e) => ShowHome();

    private Task ProcessQueueAsync() => _queue.ProcessAsync(_jobs);

    private async Task RunQueueJobAsync(DownloadJob next)
    {
        _isBusy = true;
        try
        {
            _activeJob = next;
            if (_selectedJob == next) UpdateDownloadActions();
            await _service.RunAsync(next);
            if (next.State == JobState.Completed || next.State == JobState.Failed)
                AddHistory(next);
        }
        finally
        {
            _isBusy = false;
            _activeJob = null;
            UpdateTopBar();
            if (_selectedJob != null) UpdateDownloadActions();
        }
    }

    private void PauseButton_Click(object sender, RoutedEventArgs e)
    {
        var job = _selectedJob ?? _activeJob;
        if (job == null) return;
        if (job.State != JobState.Downloading && job.State != JobState.Resolving) return;
        _service.Pause(job);
        AppendLog(L["PauseMsg"] + " " + job.Name);
    }

    private void ResumeButton_Click(object sender, RoutedEventArgs e)
    {
        var job = _selectedJob ?? _activeJob;
        if (job == null) return;

        if (job.State == JobState.Queued)
        {
            _ = ProcessQueueAsync();
            return;
        }

        if (job.State == JobState.Paused || job.State == JobState.Failed || job.State == JobState.Canceled)
        {
            job.Error = "";
            job.Progress = 0;
            job.ProgressText = "0%";
            job.DownloadedText = "";
            job.RemainingText = "";
            job.SpeedText = "";
            job.State = JobState.Queued;
            job.Status = L["StatusQueued"];
            _lastJobState.Remove(job.Id);
            _lastJobStatus.Remove(job.Id);
            _nextMilestone[job.Id] = AnnouncementPolicy.NextMilestone(0, _announceProgressStep == 0 ? 100 : _announceProgressStep);
            AppendLog(L["ResumeMsg"] + " " + job.Name);
            StatusText.Announce(L.Format("ResumeMsgDetail", job.Name));
            UpdateDownloadActions();
            _ = ProcessQueueAsync();
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        var job = _selectedJob ?? _activeJob;
        if (job == null) return;
        _service.Cancel(job);
        AppendLog(L["CancelMsg"] + " " + job.Name);
        StatusText.Announce(L.Format("CancelMsgDetail", job.Name));
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = _selectedJob?.OutputFolder ?? _downloadFolder;
        if (string.IsNullOrWhiteSpace(folder)) EnsureDownloadFolder();
        folder = string.IsNullOrWhiteSpace(folder) ? _downloadFolder : folder;
        try
        {
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            var file = _selectedJob?.FilePath;
            if (!string.IsNullOrWhiteSpace(file) && File.Exists(file))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{file}\"") { UseShellExecute = true });
            else
                Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ErrorLogService.Instance.LogException(ex, "FileSystem", _selectedJob?.Name ?? "", folder, L["OpenFolderError"]);
            Announce(L["OpenFolderError"]);
            MessageBox.Show(this, L["OpenFolderError"] + "\n" + ex.Message, L["AppTitle"], MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BackHome_Click(object sender, RoutedEventArgs e) => ShowHome();

    private void JobsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelection) return;
        if (JobsListBox.SelectedItem is DownloadJob job)
        {
            ShowDownload(job);
            // Immediately speak the selected row (name, status, progress) when moving with arrows.
            StatusText.Announce(BuildJobSpeech(job));
        }
    }

    private void ToggleList_Click(object sender, RoutedEventArgs e)
    {
        if (_jobs.Count == 0)
        {
            _isListOpen = false;
            UpdateTopBar();
            return;
        }
        SetListVisible(!_isListOpen);
    }

    // ---------------------------------------------------------------------
    // Zoom, theme, full screen
    // ---------------------------------------------------------------------

    private void ApplyZoom(double value, bool announce)
    {
        _zoom = Math.Clamp(Math.Round(value, 2), MinZoom, MaxZoom);
        ZoomTransform.ScaleX = _zoom;
        ZoomTransform.ScaleY = _zoom;
        UpdateZoomMinSize();
        if (announce)
        {
            SaveSettings();
            Announce(L.Format("ZoomChanged", (int)Math.Round(_zoom * 100)));
        }
    }

    private void UpdateZoomMinSize()
    {
        if (RootScroll.ViewportWidth <= 0 || RootScroll.ViewportHeight <= 0) return;
        var targetWidth = RootScroll.ViewportWidth / _zoom;
        var targetHeight = RootScroll.ViewportHeight / _zoom;
        // Width must be constrained (not only MinWidth): inside a ScrollViewer the content is
        // measured with infinite width, which would otherwise prevent text wrapping and overflow.
        if (double.IsNaN(ZoomRoot.Width) || Math.Abs(ZoomRoot.Width - targetWidth) > 0.5)
            ZoomRoot.Width = targetWidth;
        if (double.IsNaN(ZoomRoot.MinHeight) || Math.Abs(ZoomRoot.MinHeight - targetHeight) > 0.5)
            ZoomRoot.MinHeight = targetHeight;
    }

    private void RootScroll_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateZoomMinSize();

    private void RootScroll_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (Math.Abs(e.ViewportWidthChange) > 0.01 || Math.Abs(e.ViewportHeightChange) > 0.01)
            UpdateZoomMinSize();
    }

    private void ZoomIn()
    {
        var target = Math.Floor(_zoom * 10 + 0.5 + 1) / 10;
        ApplyZoom(target, announce: true);
    }

    private void ZoomOut()
    {
        var target = Math.Ceiling(_zoom * 10 - 0.5 - 1) / 10;
        ApplyZoom(target, announce: true);
    }

    private void ZoomReset() => ApplyZoom(1.0, announce: true);

    private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        e.Handled = true;
        if (e.Delta > 0) ZoomIn();
        else if (e.Delta < 0) ZoomOut();
    }

    private void MenuZoomIn_Click(object sender, RoutedEventArgs e) => ZoomIn();
    private void MenuZoomOut_Click(object sender, RoutedEventArgs e) => ZoomOut();
    private void MenuZoomReset_Click(object sender, RoutedEventArgs e) => ZoomReset();

    private void MenuTheme_Click(object sender, RoutedEventArgs e) => ToggleTheme();

    private void MenuToggleSounds_Click(object sender, RoutedEventArgs e) => ToggleSounds();

    private void ToggleSounds()
    {
        var next = SoundService.Instance.Settings.Clone();
        next.Enabled = !next.Enabled;
        SoundService.Instance.Settings = next;
        SaveSettings();
        Announce(L[next.Enabled ? "SoundsOn" : "SoundsOff"]);
    }

    private void ToggleTheme()
    {
        _isDarkTheme = !_isDarkTheme;
        ThemeService.Apply(_isDarkTheme);
        SaveSettings();
        Announce(_isDarkTheme ? L["ThemeDark"] : L["ThemeLight"]);
    }

    private void SystemParameters_StaticPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
            Dispatcher.BeginInvoke(() => ThemeService.Apply(_isDarkTheme));
    }

    private void MenuFullscreen_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();

    private void ToggleFullscreen()
    {
        if (!_isFullScreen)
        {
            _prevWindowState = WindowState;
            _prevWindowStyle = WindowStyle;
            _prevResizeMode = ResizeMode;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
            _isFullScreen = true;
            Announce(L["FullscreenOn"]);
        }
        else
        {
            WindowStyle = _prevWindowStyle;
            ResizeMode = _prevResizeMode;
            WindowState = _prevWindowState;
            _isFullScreen = false;
            Announce(L["FullscreenOff"]);
        }
    }

    // ---------------------------------------------------------------------
    // Drag and drop
    // ---------------------------------------------------------------------

    private static bool HasDroppableContent(IDataObject data) =>
        data.GetDataPresent(DataFormats.UnicodeText) ||
        data.GetDataPresent(DataFormats.Text) ||
        data.GetDataPresent(DataFormats.FileDrop);

    private void Window_PreviewDragEnter(object sender, DragEventArgs e)
    {
        if (!HasDroppableContent(e.Data)) return;
        e.Effects = DragDropEffects.Copy;
        DropOverlay.Visibility = Visibility.Visible;
        e.Handled = true;
    }

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        if (!HasDroppableContent(e.Data)) return;
        e.Effects = DragDropEffects.Copy;
        DropOverlay.Visibility = Visibility.Visible;
        e.Handled = true;
    }

    private void Window_PreviewDragLeave(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
    }

    private void Window_PreviewDrop(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
        if (!HasDroppableContent(e.Data)) return;
        e.Handled = true;

        var url = ExtractDroppedUrl(e.Data);
        if (string.IsNullOrWhiteSpace(url))
        {
            Announce(L["InvalidUrl"]);
            return;
        }

        ShowHome(focusUrl: false);
        UrlTextBox.Text = url;
        UrlTextBox.Focus();
        UrlTextBox.CaretIndex = UrlTextBox.Text.Length;
        Announce(L["LinkDropped"]);
        SoundService.Instance.Play(AppSoundEvent.LinkPasted);
    }

    private static string? ExtractDroppedUrl(IDataObject data)
    {
        string? text = null;
        try
        {
            if (data.GetDataPresent(DataFormats.UnicodeText))
                text = data.GetData(DataFormats.UnicodeText) as string;
            else if (data.GetDataPresent(DataFormats.Text))
                text = data.GetData(DataFormats.Text) as string;
        }
        catch { }

        if (string.IsNullOrWhiteSpace(text) && data.GetDataPresent(DataFormats.FileDrop) &&
            data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
        {
            try
            {
                var file = files[0];
                var ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext is ".txt" or ".url")
                {
                    var info = new FileInfo(file);
                    if (info.Length <= 64 * 1024)
                    {
                        var content = File.ReadAllText(file);
                        foreach (var raw in content.Split('\n'))
                        {
                            var line = raw.Trim();
                            if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                            {
                                text = line[4..].Trim();
                                break;
                            }
                            if (Uri.TryCreate(line, UriKind.Absolute, out var u) &&
                                (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps))
                            {
                                text = line;
                                break;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        if (string.IsNullOrWhiteSpace(text)) return null;

        var match = Regex.Match(text, @"https?://[^\s""<>]+", RegexOptions.IgnoreCase);
        if (match.Success) return match.Value.Trim();

        // Some apps drop "www.example.com/..." without a scheme.
        var bare = text.Trim();
        if (Regex.IsMatch(bare, @"^[\w.-]+\.[A-Za-z]{2,}(/\S*)?$"))
            return "https://" + bare;
        return null;
    }

    // ---------------------------------------------------------------------
    // Menus
    // ---------------------------------------------------------------------

    private void MenuNewDownload_Click(object sender, RoutedEventArgs e) => ShowHome();

    private void MenuExit_Click(object sender, RoutedEventArgs e)
    {
        _exitRequested = true;
        Close();
    }

    private void MenuHideToTray_Click(object sender, RoutedEventArgs e) => HideToTray();

    private void MenuStatus_Click(object sender, RoutedEventArgs e) => AnnounceStatusNow();

    private void MenuGithub_Click(object sender, RoutedEventArgs e) => OpenExternal(AppInfo.GitHubUrl);

    private async void MenuCheckUpdates_Click(object sender, RoutedEventArgs e) => await CheckForUpdatesInteractiveAsync();

    private void MenuSettings_Click(object sender, RoutedEventArgs e) => OpenSettings();

    private void MenuHistory_Click(object sender, RoutedEventArgs e)
    {
        var window = new HistoryWindow(_history, () =>
        {
            _history.Clear();
            SaveHistory();
            RefreshDashboardStats();
            RebuildCategoryCards();
            Announce(L["HistoryCleared"]);
        }, entry =>
        {
            if (!Uri.TryCreate(entry.Url, UriKind.Absolute, out var uri)) return;
            FileCategory? cat = Enum.TryParse<FileCategory>(entry.Category, out var parsed) ? parsed : null;
            AddDownloadJob(uri, playlistMode: false, name: entry.Name, category: cat, outputFolder: entry.Folder);
        })
        { Owner = this };
        window.ShowDialog();
    }

    private void MenuErrorLog_Click(object sender, RoutedEventArgs e) => OpenErrorLog();

    private void MenuAllDownloads_Click(object sender, RoutedEventArgs e) => OpenDownloadsBrowser();

    private void StatsCompletedButton_Click(object sender, RoutedEventArgs e)
    {
        var latest = _jobs.Where(j => j.State == JobState.Completed && !string.IsNullOrWhiteSpace(j.FilePath) && File.Exists(j.FilePath))
            .LastOrDefault();
        if (latest != null)
        {
            OpenFile(latest);
            return;
        }

        var historyEntry = _history.OrderByDescending(h => h.Date)
            .FirstOrDefault(h => (h.StatusKey == "done" || h.Status.Contains("Done", StringComparison.OrdinalIgnoreCase) || h.Status.Contains("مكتمل", StringComparison.OrdinalIgnoreCase))
                                 && !string.IsNullOrWhiteSpace(h.Folder) && !string.IsNullOrWhiteSpace(h.Name));
        if (historyEntry != null)
        {
            var path = Path.Combine(historyEntry.Folder, historyEntry.Name);
            try
            {
                if (File.Exists(path))
                {
                    Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                    return;
                }
                if (Directory.Exists(historyEntry.Folder))
                {
                    Process.Start(new ProcessStartInfo(historyEntry.Folder) { UseShellExecute = true });
                    return;
                }
            }
            catch (Exception ex)
            {
                ErrorLogService.Instance.LogException(ex, "FileSystem", historyEntry.Name, historyEntry.Folder, L["OpenFileError"]);
            }
        }

        OpenDownloadsBrowser();
    }

    private void OpenDownloadsBrowser()
    {
        EnsureDownloadFolder();
        var entries = new List<DownloadEntry>();
        foreach (var job in _jobs)
        {
            entries.Add(new DownloadEntry
            {
                Name = job.Name,
                Url = job.Url,
                Folder = job.OutputFolder,
                FilePath = job.FilePath,
                Status = job.Status,
                CategoryLabel = job.CategoryLabel,
                Job = job
            });
        }
        foreach (var h in _history.OrderByDescending(x => x.Date))
        {
            if (_jobs.Any(j => string.Equals(j.Url, h.Url, StringComparison.Ordinal))) continue;
            var path = string.IsNullOrWhiteSpace(h.Name) || string.IsNullOrWhiteSpace(h.Folder)
                ? ""
                : Path.Combine(h.Folder, h.Name);
            FileCategory? cat = Enum.TryParse<FileCategory>(h.Category, out var parsed) ? parsed : null;
            entries.Add(new DownloadEntry
            {
                Name = h.Name,
                Url = h.Url,
                Folder = h.Folder,
                FilePath = File.Exists(path) ? path : "",
                Status = h.DisplayStatus,
                CategoryLabel = cat.HasValue ? L[FileCategorizer.GetLocalizationKey(cat.Value)] : "",
                History = h
            });
        }
        var window = new DownloadsWindow(entries, _downloadFolder, _autoOrganizeByCategory,
            entry =>
            {
                if (!Uri.TryCreate(entry.Url, UriKind.Absolute, out var uri)) return;
                FileCategory? cat = entry.Job?.Category;
                if (cat == null && entry.History != null && Enum.TryParse<FileCategory>(entry.History.Category, out var parsed))
                    cat = parsed;
                AddDownloadJob(uri, playlistMode: false, name: entry.Name, category: cat,
                    outputFolder: string.IsNullOrWhiteSpace(entry.Folder) ? null : entry.Folder);
            },
            entry =>
            {
                if (entry.Job != null) RemoveJob(entry.Job);
            })
        { Owner = this };
        window.ShowDialog();
        RefreshDashboardStats();
        RebuildCategoryCards();
    }

    private void OpenErrorLog()
    {
        var window = new ErrorLogWindow { Owner = this };
        window.ShowDialog();
        RefreshDashboardStats();
    }

    private void MenuHowTo_Click(object sender, RoutedEventArgs e) => OpenHelp(0);

    private void MenuShortcuts_Click(object sender, RoutedEventArgs e) => OpenHelp(1);

    private void MenuAbout_Click(object sender, RoutedEventArgs e) => OpenHelp(2);

    private void MenuLicense_Click(object sender, RoutedEventArgs e) => OpenHelp(3);

    private void OpenHelp(int tab)
    {
        var window = new HelpWindow(tab) { Owner = this };
        window.ShowDialog();
    }

    private void OpenSettings()
    {
        EnsureDownloadFolder();
        var announceProgress = _announceProgressStep switch { 25 => "every25", 0 => "completeOnly", _ => "every10" };
        var dlg = new SettingsWindow(L.Language, _downloadFolder, _autoStart, _autoOrganizeByCategory, _keepHistory, _formatKey, _isDarkTheme, _checkUpdates, _clipboardLinkCapture,
            announceProgress, _cookiesBrowser, _skipQueueRestore,
            () => { _clipboardHandledUrls.Clear(); SaveSettings(); },
            () => _jobs.Any(j => j.State == JobState.Resolving || j.State == JobState.Downloading || j.State == JobState.Paused),
            SoundService.Instance.Settings.Clone(), _runInBackground)
        { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            _downloadFolder = dlg.FolderPath;
            _autoStart = dlg.AutoStart;
            _autoOrganizeByCategory = dlg.AutoOrganizeByCategory;
            _keepHistory = dlg.KeepHistory;
            _formatKey = dlg.FormatKey;
            _checkUpdates = dlg.CheckUpdates;
            _clipboardLinkCapture = dlg.ClipboardLinkCapture;
            _cookiesBrowser = dlg.CookiesBrowser;
            _skipQueueRestore = dlg.SkipQueueRestore;
            _runInBackground = dlg.RunInBackground;
            if (_runInBackground) EnsureTrayIcon(); else DisposeTray();
            _announceProgressStep = dlg.AnnounceProgress switch { "every25" => 25, "completeOnly" => 0, _ => 10 };
            SoundService.Instance.Settings = dlg.SoundsSettings;
            if (_isDarkTheme != dlg.DarkTheme)
            {
                _isDarkTheme = dlg.DarkTheme;
                ThemeService.Apply(_isDarkTheme);
            }
            if (L.Language != dlg.SelectedLanguage)
                L.Language = dlg.SelectedLanguage;
            ApplyLanguage();
            SaveSettings();
            StatusText.Announce(L["SettingsSaved"]);
        }
    }

    private void ShowWelcome()
    {
        var welcome = new WelcomeWindow(L.Language) { Owner = this };
        welcome.ShowDialog();
        L.Language = welcome.SelectedLanguage;
        ApplyLanguage();
        _welcomeCompleted = true;
        SaveSettings();
    }

    // ---------------------------------------------------------------------
    // Updates and developer links
    // ---------------------------------------------------------------------

    private async Task RunStartupUpdateCheckAsync()
    {
        try
        {
            await Task.Delay(2500);
            if (!IsLoaded || !_checkUpdates) return;
            if (_lastUpdateCheckUtc.HasValue && DateTime.UtcNow - _lastUpdateCheckUtc.Value < TimeSpan.FromHours(24))
                return;
            var info = await _updateService.CheckAsync(etag: _updateEtag);
            if (!info.HasError) CacheUpdateResult(info);
            if (info.HasError || !info.UpdateAvailable || string.IsNullOrWhiteSpace(info.LatestVersion)) return;
            if (IsLoaded)
                StatusText.Announce(L.Format("UpdateAvailableStatus", info.LatestVersion));
        }
        catch
        {
            // Silent automatic check: network errors must never disturb the user.
        }
    }

    private async Task CheckForUpdatesInteractiveAsync()
    {
        if (_updateCheckRunning) return;
        _updateCheckRunning = true;
        StatusText.Announce(L["CheckingUpdates"]);
        try
        {
            var info = await _updateService.CheckAsync(etag: _updateEtag);
            if (!info.HasError && !info.NotModified)
                CacheUpdateResult(info);
            if (!IsLoaded) return;
            if (info.HasError)
            {
                var detail = info.Error == "no-release" ? L["UpdateNoRelease"] :
                    info.Error == "rate-limit" ? L["UpdateRateLimited"] : (info.Error ?? "");
                var errorMsg = L.Format("UpdateCheckFailed", detail);
                StatusText.Announce(errorMsg);
                MessageBox.Show(this, errorMsg, L["CheckUpdatesTitle"], MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (info.UpdateAvailable)
            {
                var notes = (info.ReleaseNotes ?? "").Trim();
                if (notes.Length > 700) notes = notes[..700] + "…";
                var prompt = L.Format("UpdateFoundPrompt", info.LatestVersion, info.CurrentVersion, notes);
                StatusText.Announce(L.Format("UpdateAvailable", info.LatestVersion, info.CurrentVersion));
                var answer = MessageBox.Show(this, prompt, L["UpdateFoundTitle"], MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (answer == MessageBoxResult.Yes)
                    await DownloadAndInstallUpdateAsync(info);
            }
            else
            {
                var msg = L.Format("UpdateUpToDate", info.CurrentVersion);
                StatusText.Announce(msg);
                MessageBox.Show(this, msg, L["UpToDateTitle"], MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        finally
        {
            _updateCheckRunning = false;
        }
    }

    private void OpenExternal(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            StatusText.Announce(L["OpenReleaseError"]);
            MessageBox.Show(this, L["OpenReleaseError"] + "\n" + url, L["CheckUpdatesTitle"], MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async Task DownloadAndInstallUpdateAsync(UpdateInfo info)
    {
        if (string.IsNullOrWhiteSpace(info.InstallerDownloadUrl) || string.IsNullOrWhiteSpace(info.ChecksumDownloadUrl))
        {
            OpenExternal(info.ReleaseUrl);
            return;
        }
        try
        {
            var version = string.IsNullOrWhiteSpace(info.LatestVersion) ? "latest" : info.LatestVersion;
            foreach (var c in Path.GetInvalidFileNameChars()) version = version.Replace(c, '_');
            var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            var destination = Path.Combine(downloads, $"EasyDownload-Setup-{version}.exe");
            var checksumPath = Path.Combine(downloads, $"SHA256SUMS-{version}.txt");
            StatusText.Announce(L["DownloadingUpdateIndeterminate"]);
            await _updateService.DownloadFileAsync(info.InstallerDownloadUrl, destination, null);
            await _updateService.DownloadFileAsync(info.ChecksumDownloadUrl, checksumPath, null);
            var checksumText = await File.ReadAllTextAsync(checksumPath);
            var expected = UpdateService.ParseExpectedSha256(checksumText, Path.GetFileName(destination));
            if (string.IsNullOrWhiteSpace(expected) || !UpdateService.VerifySha256(destination, expected))
            {
                try { File.Delete(destination); } catch { }
                MessageBox.Show(this, L.Format("UpdateHashMismatch", destination), L["CheckUpdatesTitle"], MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            await InstallVerifiedUpdateAsync(info, destination, this);
        }
        catch (Exception ex)
        {
            ErrorLogService.Instance.LogException(ex, "Update", info.LatestVersion ?? "update", info.InstallerDownloadUrl ?? "");
            StatusText.Announce(L.Format("UpdateCheckFailed", ex.Message));
            MessageBox.Show(this, L.Format("UpdateCheckFailed", ex.Message), L["CheckUpdatesTitle"], MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    internal async Task InstallVerifiedUpdateAsync(UpdateInfo info, string destination, Window owner)
    {
        AlertText.Announce(L["UpdateReadyToInstall"]);
        var answer = MessageBox.Show(owner, L.Format("UpdateRunNowConfirm", info.LatestVersion), L["CheckUpdatesTitle"],
            MessageBoxButton.YesNo, MessageBoxImage.Information);
        if (answer != MessageBoxResult.Yes) return;

        var active = _jobs.Where(job => job.State is JobState.Downloading or JobState.Resolving).ToList();
        if (active.Count > 0)
        {
            var cancelAnswer = MessageBox.Show(owner, L["ConfirmExit"], L["AppTitle"], MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (cancelAnswer != MessageBoxResult.Yes) return;
            foreach (var job in active) _service.Cancel(job);
            await Task.Delay(250);
        }
        SaveSettings();
        SaveHistory();
        SaveQueue();
        try
        {
            _allowExit = true;
            Process.Start(new ProcessStartInfo(destination)
            {
                UseShellExecute = true,
                Arguments = "/NORESTART /RESTARTAPPLICATIONS=no"
            });
            Application.Current.Shutdown();
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            AlertText.Announce(L["UpdateElevationDenied"]);
            MessageBox.Show(owner, L["UpdateElevationDenied"], L["CheckUpdatesTitle"], MessageBoxButton.OK, MessageBoxImage.Warning);
            OpenExternal(info.ReleaseUrl);
        }
        catch (Exception ex)
        {
            AlertText.Announce(L.Format("UpdateInstallFailed", ex.Message));
            MessageBox.Show(owner, L.Format("UpdateInstallFailed", ex.Message), L["CheckUpdatesTitle"], MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ---------------------------------------------------------------------
    // Keyboard: F6 (menu), F11, F1, shortcuts
    // ---------------------------------------------------------------------

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        var none = Keyboard.Modifiers == ModifierKeys.None;

        if (key == Key.F6 && none)
        {
            e.Handled = true;
            FocusMenu();
            return;
        }
        if (key == Key.F11)
        {
            e.Handled = true;
            ToggleFullscreen();
            return;
        }
        if (key == Key.F1)
        {
            e.Handled = true;
            OpenHelp(0);
            return;
        }
        if (key == Key.F9 && none)
        {
            e.Handled = true;
            AnnounceStatusNow();
            return;
        }
        if (key == Key.Escape)
        {
            if (_isListOpen && _jobs.Count > 0)
            {
                e.Handled = true;
                SetListVisible(false);
                return;
            }
            if (InspectionView.Visibility == Visibility.Visible ||
                DownloadView.Visibility == Visibility.Visible ||
                PlaylistView.Visibility == Visibility.Visible)
            {
                e.Handled = true;
                ShowHome();
                return;
            }
        }
        if (ctrl && (key == Key.OemPlus || key == Key.Add))
        {
            e.Handled = true;
            ZoomIn();
            return;
        }
        if (ctrl && (key == Key.OemMinus || key == Key.Subtract))
        {
            e.Handled = true;
            ZoomOut();
            return;
        }
        if (ctrl && (key == Key.D0 || key == Key.NumPad0))
        {
            e.Handled = true;
            ZoomReset();
            return;
        }
        if (ctrl && key == Key.N)
        {
            e.Handled = true;
            ShowHome();
            return;
        }
        if (ctrl && key == Key.OemComma)
        {
            e.Handled = true;
            OpenSettings();
            return;
        }
        if (ctrl && key == Key.D)
        {
            e.Handled = true;
            ToggleList_Click(sender, e);
            return;
        }
        if (ctrl && key == Key.B)
        {
            e.Handled = true;
            OpenDownloadsBrowser();
            return;
        }
        if (ctrl && key == Key.H)
        {
            e.Handled = true;
            MenuHistory_Click(sender, e);
            return;
        }
        if (ctrl && key == Key.T)
        {
            e.Handled = true;
            ToggleTheme();
            return;
        }
        if (ctrl && key == Key.M)
        {
            e.Handled = true;
            HideToTray();
            return;
        }
        if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && key == Key.S)
        {
            e.Handled = true;
            ToggleSounds();
            return;
        }
        if (key == Key.F2 && none)
        {
            e.Handled = true;
            OpenHelp(1);
            return;
        }
        if (ctrl && key == Key.L)
        {
            e.Handled = true;
            OpenErrorLog();
            return;
        }
        if (ctrl && key == Key.P)
        {
            e.Handled = true;
            var job = _selectedJob ?? _activeJob;
            if (job == null) return;
            if (job.State == JobState.Downloading || job.State == JobState.Resolving)
                PauseButton_Click(sender, e);
            else if (job.State == JobState.Paused || job.State == JobState.Failed)
                ResumeButton_Click(sender, e);
        }
    }

    private void FocusMenu()
    {
        if (MainMenu.IsKeyboardFocusWithin)
        {
            if (HomeView.Visibility == Visibility.Visible) UrlTextBox.Focus();
            else BackHomeButton.Focus();
            return;
        }
        MainMenu.Focus();
        if (MainMenu.Items.Count > 0 && MainMenu.Items[0] is MenuItem first)
            first.Focus();
    }

    // ---------------------------------------------------------------------
    // Service events
    // ---------------------------------------------------------------------

    private void OnNotification(DownloadJob job, string message)
    {
        if (_allowExit || Dispatcher.HasShutdownStarted) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_allowExit || Dispatcher.HasShutdownStarted) return;
            AppendLog(message);
            if (job.State is JobState.Completed or JobState.Failed or JobState.Canceled or JobState.Paused)
                AlertText.Announce(message);
            else
                StatusText.Announce(message);
            UpdateMenuStatusName();
        });
    }

    private void OnJobChanged(DownloadJob job)
    {
        if (_allowExit || Dispatcher.HasShutdownStarted) return;
        // Called from background threads many times per second: coalesce UI work into one flush.
        lock (_dirtyJobs)
        {
            _dirtyJobs.Add(job);
            if (_uiFlushScheduled) return;
            _uiFlushScheduled = true;
        }
        try
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(FlushJobChanges));
        }
        catch
        {
            lock (_dirtyJobs) _uiFlushScheduled = false;
        }
    }

    private void FlushJobChanges()
    {
        if (_allowExit || Dispatcher.HasShutdownStarted) return;
        List<DownloadJob> changed;
        lock (_dirtyJobs)
        {
            changed = _dirtyJobs.ToList();
            _dirtyJobs.Clear();
            _uiFlushScheduled = false;
        }

        UpdateTopBar();
        foreach (var job in changed)
        {
            if (ReferenceEquals(job, _selectedJob))
                UpdateDownloadActions();
            var stateChanged = !_lastJobState.TryGetValue(job.Id, out var priorState) || priorState != job.State;
            ProcessJobAnnouncements(job);
            if (stateChanged)
            {
                SaveQueue();
                RefreshDashboardStats();
                RebuildCategoryCards();
            }
        }
        UpdateMenuStatusName();

        // Keep the live status region up to date silently; announcements are raised separately.
        // Do not overwrite the explicit completion / error / pause message while it is still current.
        var active = _jobs.FirstOrDefault(j => j.State == JobState.Downloading || j.State == JobState.Resolving);
        if (active != null)
            StatusText.SetSilently(BuildJobSpeech(active));
    }

    private void ProcessJobAnnouncements(DownloadJob job)
    {
        _lastJobState.TryGetValue(job.Id, out var previousState);
        _lastJobStatus.TryGetValue(job.Id, out var previousStatus);
        var status = job.Status ?? "";

        if (job.State == JobState.Downloading)
        {
            if (previousState != JobState.Downloading)
            {
                _nextMilestone[job.Id] = AnnouncementPolicy.NextMilestone(0, _announceProgressStep == 0 ? 100 : _announceProgressStep);
                StatusText.Announce(L.Format("DownloadStartedAnnounce", job.Name));
                SoundService.Instance.Play(AppSoundEvent.DownloadStarted);
            }
            else if (!string.Equals(previousStatus, status, StringComparison.Ordinal) &&
                     (status == L["StatusMerging"] || status == L["ExtractAudioPending"]))
            {
                StatusText.Announce(L.Format("JobStageAnnounce", job.Name, status));
            }

            if (ReferenceEquals(job, _activeJob))
            {
                if (!_nextMilestone.TryGetValue(job.Id, out var next) || next <= 0)
                    next = AnnouncementPolicy.NextMilestone(job.Progress, _announceProgressStep == 0 ? 100 : _announceProgressStep);
                if (_announceProgressStep > 0 && job.Progress >= next && job.Progress < 100)
                {
                    var now = DateTime.UtcNow;
                    if ((now - _lastMilestoneAnnounce).TotalMilliseconds >= 1500)
                    {
                        _lastMilestoneAnnounce = now;
                        var step = _announceProgressStep;
                        var milestone = Math.Max(step, ((int)Math.Floor(job.Progress / step)) * step);
                        _nextMilestone[job.Id] = AnnouncementPolicy.NextMilestone(milestone, step);
                        StatusText.Announce(L.Format("ProgressAnnounce", milestone));
                    }
                }
            }
        }
        else if (job.State is JobState.Queued or JobState.Resolving)
        {
            _nextMilestone[job.Id] = AnnouncementPolicy.NextMilestone(0, _announceProgressStep == 0 ? 100 : _announceProgressStep);
        }
        else if (job.State == JobState.Completed && previousState != JobState.Completed)
        {
            SoundService.Instance.Play(AppSoundEvent.DownloadCompleted);
        }
        else if (job.State == JobState.Failed && previousState != JobState.Failed)
        {
            SoundService.Instance.Play(AppSoundEvent.DownloadFailed);
        }

        _lastJobState[job.Id] = job.State;
        _lastJobStatus[job.Id] = status;
    }

    private string BuildJobSpeech(DownloadJob job)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(job.Name)) parts.Add(job.Name);
        if (!string.IsNullOrWhiteSpace(job.CategoryLabel)) parts.Add(L["CategoryLabel"] + " " + job.CategoryLabel);
        if (!string.IsNullOrWhiteSpace(job.FormatLabel)) parts.Add(L["FormatLabel"] + " " + job.FormatLabel);
        if (!string.IsNullOrWhiteSpace(job.Status)) parts.Add(job.Status);
        if (job.State is JobState.Downloading or JobState.Paused)
        {
            if (!string.IsNullOrWhiteSpace(job.ProgressText)) parts.Add(L["ProgressLabel"] + " " + job.ProgressText);
            if (!string.IsNullOrWhiteSpace(job.DownloadedText)) parts.Add(L["DownloadedLabel"] + " " + job.DownloadedText);
            if (!string.IsNullOrWhiteSpace(job.RemainingText)) parts.Add(L["RemainingLabel"] + " " + job.RemainingText);
            if (!string.IsNullOrWhiteSpace(job.SpeedText)) parts.Add(L["SpeedLabel"] + " " + job.SpeedText);
        }
        if (job.State == JobState.Completed && !string.IsNullOrWhiteSpace(job.OutputFolder))
            parts.Add(L["FolderLabel"] + " " + job.OutputFolder);
        if (job.State == JobState.Failed && !string.IsNullOrWhiteSpace(job.Error))
            parts.Add(job.Error);
        return string.Join(" — ", parts);
    }

    private void RefreshGlobalStatus(bool announce)
    {
        var active = _jobs.FirstOrDefault(j => j.State == JobState.Downloading || j.State == JobState.Resolving);
        var job = active ?? _selectedJob ?? _jobs.LastOrDefault();
        var text = job == null ? L["Ready"] : BuildJobSpeech(job);
        if (announce) StatusText.Announce(text);
        else StatusText.SetSilently(text);
    }

    private void AnnounceStatusNow()
    {
        var active = _jobs.FirstOrDefault(j => j.State == JobState.Downloading || j.State == JobState.Resolving);
        if (active != null)
        {
            StatusText.Announce(BuildJobSpeech(active));
            return;
        }
        if (_selectedJob != null)
        {
            StatusText.Announce(BuildJobSpeech(_selectedJob));
            return;
        }
        var last = _jobs.LastOrDefault();
        StatusText.Announce(last != null ? BuildJobSpeech(last) : L["Ready"]);
    }

    private void UpdateMenuStatusName()
    {
        var active = _jobs.FirstOrDefault(j => j.State == JobState.Downloading || j.State == JobState.Resolving);
        string shortStatus;
        if (active != null)
        {
            shortStatus = active.State == JobState.Downloading
                ? L["StatusDownloading"] + " " + (Math.Floor(active.Progress / 5.0) * 5) + "%"
                : active.Status;
        }
        else if (_selectedJob != null && _selectedJob.State != JobState.Queued)
        {
            shortStatus = _selectedJob.Status;
        }
        else
        {
            shortStatus = L["Ready"];
        }

        var name = L["MenuStatus"] + " — " + shortStatus;
        if (name == _menuStatusName) return;
        _menuStatusName = name;
        AutomationProperties.SetName(MenuStatus, name);
    }

    private void AppendLog(string message)
    {
        Debug.WriteLine($"[{DateTime.Now:HH:mm:ss}] {message}");
    }

    private void Announce(string message) => StatusText.Announce(message);

    // ---------------------------------------------------------------------
    // Settings, history, folder persistence
    // ---------------------------------------------------------------------

    protected override async void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (_sessionEnding)
        {
            _allowExit = true;
        }

        if (!_allowExit && !_exitRequested && _runInBackground && _trayIcon != null && IsVisible)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        var active = _jobs.Where(j => j.State == JobState.Downloading || j.State == JobState.Resolving || j.State == JobState.Queued || j.State == JobState.Paused).ToList();
        if (!_allowExit && !_sessionEnding && active.Any(j => j.State is JobState.Downloading or JobState.Resolving))
        {
            var answer = MessageBox.Show(this, L["ConfirmExit"], L["AppTitle"], MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes)
            {
                e.Cancel = true;
                return;
            }
        }

        if (!_allowExit)
        {
            // first pass: cancel and let the async close continue once.
            _allowExit = true;
            e.Cancel = true;
            foreach (var job in _jobs.Where(j => j.State is JobState.Downloading or JobState.Resolving or JobState.Queued or JobState.Paused).ToList())
                _service.Cancel(job);
            SaveSettings();
            SaveQueue();
            try
            {
                // Give active workers a short moment to observe cancellation and persist partial state.
                await Task.Delay(350);
            }
            catch { }
            try { SoundService.Instance.Play(AppSoundEvent.AppClose, wait: true); } catch { }
            _ = Dispatcher.BeginInvoke(new Action(Close));
            return;
        }

        SaveSettings();
        SaveQueue();
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _allowExit = true;
        DisposeTray();
        _service.Notification -= OnNotification;
        _service.JobChanged -= OnJobChanged;
        ErrorLogService.Instance.EntryAdded -= OnErrorLogChanged;
        ErrorLogService.Instance.LogsCleared -= OnErrorLogsCleared;
        try { Application.Current.SessionEnding -= Current_SessionEnding; } catch { }
        try { _verifyCts?.Cancel(); _verifyCts?.Dispose(); } catch { }
        SystemParameters.StaticPropertyChanged -= SystemParameters_StaticPropertyChanged;
        base.OnClosed(e);
    }

    private void EnsureDownloadFolder()
    {
        if (string.IsNullOrWhiteSpace(_downloadFolder))
        {
            _downloadFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }
        try { Directory.CreateDirectory(_downloadFolder); } catch { }
    }

    private static string AppDataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EasyDownload");
    private static string LegacyAppDataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SimpleDownloader");
    private string SettingsPath => Path.Combine(AppDataDir, "settings.json");
    private string HistoryPath => Path.Combine(AppDataDir, "history.json");

    private static AppLanguage? ReadInstallerLanguage()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\EasyDownload");
            var value = key?.GetValue("InstallerLanguage") as string;
            if (string.Equals(value, "english", StringComparison.OrdinalIgnoreCase)) return AppLanguage.English;
            if (string.Equals(value, "arabic", StringComparison.OrdinalIgnoreCase)) return AppLanguage.Arabic;
        }
        catch { }
        return null;
    }

    private void EnsureTrayIcon()
    {
        if (!_runInBackground) return;
        if (_trayIcon != null)
        {
            UpdateTrayText();
            return;
        }
        try
        {
            System.Drawing.Icon icon;
            var streamInfo = Application.GetResourceStream(new Uri("pack://application:,,,/EasyDownload;component/Assets/app.ico", UriKind.Absolute));
            if (streamInfo != null)
            {
                using var stream = streamInfo.Stream;
                icon = new System.Drawing.Icon(stream);
            }
            else
            {
                icon = System.Drawing.SystemIcons.Application;
            }
            _trayMenu = new System.Windows.Forms.ContextMenuStrip();
            _trayOpenItem = new System.Windows.Forms.ToolStripMenuItem();
            _trayOpenItem.Click += (_, _) => Dispatcher.Invoke(ShowFromTray);
            _trayExitItem = new System.Windows.Forms.ToolStripMenuItem();
            _trayExitItem.Click += (_, _) => Dispatcher.Invoke(() => { _exitRequested = true; Close(); });
            _trayMenu.Items.Add(_trayOpenItem);
            _trayMenu.Items.Add(_trayExitItem);
            _trayIcon = new System.Windows.Forms.NotifyIcon
            {
                Icon = icon,
                ContextMenuStrip = _trayMenu,
                Visible = true
            };
            _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(ShowFromTray);
            UpdateTrayText();
        }
        catch
        {
            _trayIcon = null;
        }
    }

    private void DisposeTray()
    {
        if (_trayIcon != null)
        {
            try { _trayIcon.Visible = false; _trayIcon.Dispose(); } catch { }
            _trayIcon = null;
        }
        if (_trayMenu != null)
        {
            try { _trayMenu.Dispose(); } catch { }
            _trayMenu = null;
        }
        _trayOpenItem = null;
        _trayExitItem = null;
    }

    private void UpdateTrayText()
    {
        if (_trayIcon == null) return;
        try
        {
            _trayIcon.Text = L["AppShortName"];
            if (_trayOpenItem != null) _trayOpenItem.Text = L["TrayOpen"];
            if (_trayExitItem != null) _trayExitItem.Text = L["TrayExit"];
        }
        catch { }
    }

    private void HideToTray()
    {
        if (!_runInBackground || _trayIcon == null)
        {
            Announce(L["TrayUnavailable"]);
            return;
        }
        Hide();
        try
        {
            _trayIcon.ShowBalloonTip(2500, L["TrayBalloonTitle"], L["TrayBalloonText"], System.Windows.Forms.ToolTipIcon.Info);
        }
        catch { }
    }

    private void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        if (HomeView.Visibility == Visibility.Visible) UrlTextBox.Focus();
    }

    private static string ExistingConfigFile(string fileName)
    {
        var current = Path.Combine(AppDataDir, fileName);
        if (File.Exists(current)) return current;
        var legacy = Path.Combine(LegacyAppDataDir, fileName);
        return File.Exists(legacy) ? legacy : current;
    }

    private void LoadSettings()
    {
        var languageFromSettings = false;
        try
        {
            var path = ExistingConfigFile("settings.json");
            if (File.Exists(path) || File.Exists(path + ".bak"))
            {
                var text = AtomicFile.ReadAllTextWithBackup(path, out var readError);
                if (text is null)
                {
                    if (readError != null) ErrorLogService.Instance.LogException(readError, "Settings", "LoadSettings", path);
                }
                else
                {
                    var s = JsonSerializer.Deserialize<Settings>(text);
                    if (s != null)
                    {
                        _welcomeCompleted = s.FirstRunCompleted ?? true;
                        if (!string.IsNullOrWhiteSpace(s.Folder)) _downloadFolder = s.Folder;
                        if (s.Language == "en") { L.Language = AppLanguage.English; languageFromSettings = true; }
                        else if (s.Language == "ar") { L.Language = AppLanguage.Arabic; languageFromSettings = true; }
                        _runInBackground = s.RunInBackground ?? true;
                        _autoStart = s.AutoStart ?? true;
                        _autoOrganizeByCategory = s.AutoOrganizeByCategory ?? true;
                        _keepHistory = s.KeepHistory ?? true;
                        _checkUpdates = s.CheckUpdates ?? true;
                        _clipboardLinkCapture = s.ClipboardLinkCapture ?? true;
                        _isDarkTheme = s.DarkTheme ?? false;
                        if (!string.IsNullOrWhiteSpace(s.Format) && FormatOptions.Any(o => o.Key == s.Format))
                            _formatKey = s.Format;
                        if (s.Zoom is double z) _zoom = Math.Clamp(z, MinZoom, MaxZoom);
                        if (s.ClipboardHandledUrls != null)
                            foreach (var hash in ClipboardPolicy.Normalize(s.ClipboardHandledUrls))
                                _clipboardHandledUrls.Add(hash);
                        _cookiesBrowser = string.IsNullOrWhiteSpace(s.CookiesBrowser) ? "none" : s.CookiesBrowser;
                        _skipQueueRestore = s.SkipQueueRestore ?? false;
                        _announceProgressStep = s.AnnounceProgress switch { "every25" => 25, "completeOnly" => 0, _ => 10 };
                        _lastUpdateCheckUtc = s.LastUpdateCheckUtc;
                        _lastKnownLatestVersion = s.LastKnownLatestVersion ?? "";
                        _updateEtag = s.UpdateEtag ?? "";
                        SoundService.Instance.Settings = SoundService.Normalize(s.Sounds);
                    }
                }
            }
            else
            {
                _welcomeCompleted = false;
            }
        }
        catch (Exception ex)
        {
            ErrorLogService.Instance.LogException(ex, "Settings", "LoadSettings", SettingsPath);
        }
        if (!languageFromSettings && ReadInstallerLanguage() is AppLanguage installerLanguage)
            L.Language = installerLanguage;
        EnsureDownloadFolder();
    }

    private void SaveSettings()
    {
        try
        {
            var s = new Settings
            {
                Folder = _downloadFolder,
                Language = L.IsEnglish ? "en" : "ar",
                AutoStart = _autoStart,
                AutoOrganizeByCategory = _autoOrganizeByCategory,
                KeepHistory = _keepHistory,
                CheckUpdates = _checkUpdates,
                ClipboardLinkCapture = _clipboardLinkCapture,
                Format = _formatKey,
                Zoom = _zoom,
                DarkTheme = _isDarkTheme,
                ClipboardHandledUrls = _clipboardHandledUrls.ToList(),
                CookiesBrowser = _cookiesBrowser,
                SkipQueueRestore = _skipQueueRestore,
                AnnounceProgress = _announceProgressStep switch { 25 => "every25", 0 => "completeOnly", _ => "every10" },
                LastUpdateCheckUtc = _lastUpdateCheckUtc,
                LastKnownLatestVersion = _lastKnownLatestVersion,
                UpdateEtag = _updateEtag,
                FirstRunCompleted = _welcomeCompleted,
                RunInBackground = _runInBackground,
                Sounds = SoundService.Instance.Settings.Clone()
            };
            AtomicFile.WriteAllText(SettingsPath, JsonSerializer.Serialize(s, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            ErrorLogService.Instance.LogException(ex, "Settings", "SaveSettings", SettingsPath);
        }
    }

    private void LoadHistory()
    {
        try
        {
            var path = ExistingConfigFile("history.json");
            if (!File.Exists(path) && !File.Exists(path + ".bak")) return;
            var text = AtomicFile.ReadAllTextWithBackup(path, out var error);
            if (text is null)
            {
                if (error != null) ErrorLogService.Instance.LogException(error, "Settings", "LoadHistory", path);
                return;
            }
            var items = JsonSerializer.Deserialize<List<HistoryEntry>>(text);
            if (items != null)
            {
                foreach (var item in items)
                {
                    if (string.IsNullOrWhiteSpace(item.StatusKey))
                    {
                        if (string.Equals(item.Status, "Completed", StringComparison.OrdinalIgnoreCase) ||
                            item.Status.Contains("Done", StringComparison.OrdinalIgnoreCase) ||
                            item.Status.Contains("مكتمل", StringComparison.OrdinalIgnoreCase))
                            item.StatusKey = "done";
                        else if (!string.IsNullOrWhiteSpace(item.Status))
                            item.StatusKey = "failed";
                    }
                }
                _history.AddRange(items);
            }
        }
        catch (Exception ex)
        {
            ErrorLogService.Instance.LogException(ex, "Settings", "LoadHistory", HistoryPath);
        }
    }

    private void SaveHistory()
    {
        try
        {
            var trimmed = _history.OrderByDescending(h => h.Date).Take(500).ToList();
            AtomicFile.WriteAllText(HistoryPath, JsonSerializer.Serialize(trimmed, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            ErrorLogService.Instance.LogException(ex, "Settings", "SaveHistory", HistoryPath);
        }
    }

    private void AddHistory(DownloadJob job)
    {
        if (!_keepHistory) return;
        var failedStatus = string.IsNullOrWhiteSpace(job.Error) ? L["StatusFailed"] : L["StatusFailed"] + ": " + job.Error;
        _history.Add(new HistoryEntry
        {
            Date = DateTime.Now,
            Name = job.Name,
            Url = job.Url,
            StatusKey = job.State == JobState.Completed ? "done" : "failed",
            Status = job.State == JobState.Completed ? L["StatusDone"] : failedStatus,
            Folder = job.OutputFolder,
            Category = job.Category.ToString()
        });
        SaveHistory();
        RefreshDashboardStats();
        RebuildCategoryCards();
    }

    private sealed class Settings
    {
        public string? Folder { get; set; }
        public string? Language { get; set; }
        public bool? AutoStart { get; set; }
        public bool? AutoOrganizeByCategory { get; set; }
        public bool? KeepHistory { get; set; }
        public bool? CheckUpdates { get; set; }
        public bool? ClipboardLinkCapture { get; set; }
        public string? Format { get; set; }
        public double? Zoom { get; set; }
        public bool? DarkTheme { get; set; }
        public List<string>? ClipboardHandledUrls { get; set; }
        public bool? FirstRunCompleted { get; set; }
        public string? CookiesBrowser { get; set; }
        public bool? SkipQueueRestore { get; set; }
        public string? AnnounceProgress { get; set; }
        public DateTime? LastUpdateCheckUtc { get; set; }
        public string? LastKnownLatestVersion { get; set; }
        public string? UpdateEtag { get; set; }
        public bool? RunInBackground { get; set; }
        public SoundSettings? Sounds { get; set; }
    }

    private void CacheUpdateResult(UpdateInfo info)
    {
        _lastUpdateCheckUtc = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(info.LatestVersion)) _lastKnownLatestVersion = info.LatestVersion;
        if (!string.IsNullOrWhiteSpace(info.ETag)) _updateEtag = info.ETag;
        SaveSettings();
    }

    private string QueuePath => Path.Combine(AppDataDir, "jobs.json");

    private void SaveQueue()
    {
        try { QueuePersistence.Save(QueuePath, _jobs); }
        catch (Exception ex)
        {
            ErrorLogService.Instance.LogException(ex, "Queue", "SaveQueue", QueuePath);
            AppendLog(ex.ToString());
        }
    }

    private void LoadQueue()
    {
        if (_skipQueueRestore) return;
        try
        {
            var restored = QueuePersistence.Load(QueuePath);
            foreach (var saved in restored)
            {
                var job = new DownloadJob
                {
                    Url = saved.Url,
                    Name = saved.Name,
                    FormatKey = saved.FormatKey,
                    FormatLabel = saved.IsDirectFile
                        ? (string.IsNullOrWhiteSpace(Path.GetExtension(saved.Name)) ? "" : Path.GetExtension(saved.Name).TrimStart('.').ToUpperInvariant())
                        : L[FormatLocKey(saved.FormatKey)],
                    Category = saved.Category,
                    CategoryLabel = L[FileCategorizer.GetLocalizationKey(saved.Category)],
                    CustomFileName = saved.CustomFileName,
                    IsDirectFile = saved.IsDirectFile,
                    State = saved.State,
                    Status = saved.State == JobState.Failed ? L["StatusFailed"] :
                        saved.State == JobState.Paused ? L["StatusPaused"] : L["StatusQueued"],
                    FilePath = saved.FilePath,
                    PlaylistItems = saved.PlaylistItems,
                    PlaylistMode = saved.PlaylistMode,
                    OutputFolder = saved.OutputFolder,
                    BytesReceived = saved.BytesReceived,
                    ExpectedBytes = saved.ExpectedBytes,
                    ResumeETag = saved.ResumeETag,
                    ResumeLastModified = saved.ResumeLastModified,
                    CookiesBrowser = saved.CookiesBrowser
                };
                _jobs.Add(job);
            }
            if (restored.Count > 0)
            {
                UpdateTopBar();
                AlertText.Announce(L.Format("QueueRestored", restored.Count));
            }
        }
        catch (Exception ex)
        {
            ErrorLogService.Instance.LogException(ex, "Queue", "LoadQueue", QueuePath);
            AppendLog(ex.ToString());
        }
    }
}
