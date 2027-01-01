using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using EasyDownload.Services;
using Microsoft.Win32;

namespace EasyDownload.Views;

public partial class SettingsWindow : Window
{
    private readonly AppLocalization L = AppLocalization.Instance;
    private readonly UpdateService _updateService = new();
    private readonly YtDlpEngineService _engineService = new();
    private readonly Func<bool>? _downloadActive;
    private readonly Action _clearClipboardHistory;
    private CancellationTokenSource? _updateCts;
    private CancellationTokenSource? _engineCts;
    private UpdateInfo? _lastUpdate;
    private bool _busy;
    private readonly AppLanguage _originalLanguage;
    private SoundSettings _soundDraft;
    private bool _soundUiReady;
    private readonly Dictionary<AppSoundEvent, (CheckBox Enabled, ComboBox Combo, Button Test, Button Browse)> _soundRows = new();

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

    public AppLanguage SelectedLanguage { get; private set; }
    public string FolderPath { get; private set; }
    public bool AutoStart { get; private set; }
    public bool AutoOrganizeByCategory { get; private set; }
    public bool KeepHistory { get; private set; }
    public bool CheckUpdates { get; private set; }
    public bool ClipboardLinkCapture { get; private set; }
    public bool DarkTheme { get; private set; }
    public string FormatKey { get; private set; }
    public string AnnounceProgress { get; private set; }
    public string CookiesBrowser { get; private set; }
    public bool SkipQueueRestore { get; private set; }
    public bool RunInBackground { get; private set; }
    public SoundSettings SoundsSettings { get; private set; }

    public SettingsWindow(AppLanguage language, string folder, bool autoStart, bool autoOrganizeByCategory, bool keepHistory, string formatKey, bool darkTheme, bool checkUpdates, bool clipboardLinkCapture,
        string announceProgress, string cookiesBrowser, bool skipQueueRestore, Action clearClipboardHistory, Func<bool>? downloadActive = null, SoundSettings? sounds = null, bool runInBackground = true)
    {
        InitializeComponent();
        // Keep the dialog inside the work area on small or scaled screens.
        var area = SystemParameters.WorkArea;
        MaxHeight = Math.Max(MinHeight, area.Height - 16);
        MaxWidth = Math.Max(MinWidth, area.Width - 16);
        if (Height > MaxHeight) Height = MaxHeight;
        if (Width > MaxWidth) Width = MaxWidth;

        SelectedLanguage = language;
        _originalLanguage = language;
        FolderPath = folder;
        AutoStart = autoStart;
        AutoOrganizeByCategory = autoOrganizeByCategory;
        KeepHistory = keepHistory;
        CheckUpdates = checkUpdates;
        ClipboardLinkCapture = clipboardLinkCapture;
        FormatKey = formatKey;
        AnnounceProgress = announceProgress;
        CookiesBrowser = cookiesBrowser;
        SkipQueueRestore = skipQueueRestore;
        RunInBackground = runInBackground;
        DarkTheme = darkTheme;
        _clearClipboardHistory = clearClipboardHistory;
        _downloadActive = downloadActive;
        _soundDraft = SoundService.Normalize(sounds);
        SoundsSettings = _soundDraft.Clone();
        FlowDirection = L.IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        ApplyLanguage();
        BuildSoundRows();
        SyncSoundControls();

        FolderTextBox.Text = folder;
        LanguageCombo.SelectedIndex = language == AppLanguage.Arabic ? 0 : 1;
        AutoOrganizeCheck.IsChecked = autoOrganizeByCategory;
        AutoStartCheck.IsChecked = autoStart;
        KeepHistoryCheck.IsChecked = keepHistory;
        RunInBackgroundCheck.IsChecked = runInBackground;
        CheckUpdatesCheck.IsChecked = checkUpdates;
        ClipboardLinkCaptureCheck.IsChecked = clipboardLinkCapture;
        ThemeCheck.IsChecked = darkTheme;
        SkipQueueRestoreCheck.IsChecked = skipQueueRestore;
        SelectFormat(formatKey);
        SelectTaggedItem(AnnounceProgressCombo, announceProgress);
        SelectTaggedItem(CookiesBrowserCombo, cookiesBrowser);

        Loaded += (_, _) =>
        {
            FolderTextBox.Focus();
            FolderTextBox.SelectAll();
        };
    }

    private async void EngineUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        BeginEngineOperation();
        EngineStatusText.Announce(L["EngineChecking"]);
        try
        {
            await WaitForDownloadsAsync(_engineCts?.Token ?? CancellationToken.None);
            if (_engineCts?.IsCancellationRequested == true || !IsLoaded) return;
            EngineStatusText.Announce(L["EngineDownloading"]);
            var lastPct = -100;
            var progress = new Progress<(long Received, long? Total)>(p =>
            {
                if (_engineCts?.IsCancellationRequested == true || !IsLoaded || p.Total is null || p.Total.Value <= 0) return;
                var pct = (int)Math.Min(100, p.Received * 100 / p.Total.Value);
                EngineStatusText.SetSilently(L.Format("EngineDownloadingPercent", pct));
                if (pct >= lastPct + 25)
                {
                    lastPct = pct;
                    EngineStatusText.RaiseLiveRegionChanged();
                }
            });
            var result = await _engineService.UpdateLatestAsync(progress, _engineCts?.Token ?? CancellationToken.None);
            if (_engineCts?.IsCancellationRequested == true || !IsLoaded) return;
            EngineStatusText.Announce(L.Format("EngineUpdated", result.Version));
            await RefreshEngineInfoAsync();
        }
        catch (OperationCanceledException)
        {
            if (IsLoaded) EngineStatusText.Announce(L["EngineCanceled"]);
        }
        catch (YtDlpHashMismatchException ex)
        {
            if (IsLoaded) EngineStatusText.Announce(L.Format("EngineHashMismatch", ex.Expected, ex.Actual));
        }
        catch (YtDlpChecksumMissingException)
        {
            if (IsLoaded) EngineStatusText.Announce(L["EngineChecksumMissing"]);
        }
        catch (YtDlpBackupCorruptException)
        {
            if (IsLoaded) EngineStatusText.Announce(L["EngineBackupCorrupt"]);
        }
        catch (Exception ex)
        {
            if (IsLoaded) EngineStatusText.Announce(GetEngineFailureMessage(ex, update: true));
        }
        finally
        {
            EndEngineOperation();
        }
    }

    private async void EngineRestore_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        BeginEngineOperation();
        EngineStatusText.Announce(L["EngineRestoring"]);
        try
        {
            await WaitForDownloadsAsync(_engineCts?.Token ?? CancellationToken.None);
            if (_engineCts?.IsCancellationRequested == true || !IsLoaded) return;
            await _engineService.RestorePreviousAsync(_engineCts?.Token ?? CancellationToken.None);
            if (_engineCts?.IsCancellationRequested == true || !IsLoaded) return;
            EngineStatusText.Announce(L["EngineRestored"]);
            await RefreshEngineInfoAsync();
        }
        catch (OperationCanceledException)
        {
            if (IsLoaded) EngineStatusText.Announce(L["EngineCanceled"]);
        }
        catch (YtDlpBackupCorruptException)
        {
            if (IsLoaded) EngineStatusText.Announce(L["EngineBackupCorrupt"]);
        }
        catch (Exception ex)
        {
            if (IsLoaded) EngineStatusText.Announce(GetEngineFailureMessage(ex, update: false));
        }
        finally
        {
            EndEngineOperation();
        }
    }

    private void EngineCancel_Click(object sender, RoutedEventArgs e)
    {
        try { _engineCts?.Cancel(); } catch { }
    }

    private string GetEngineFailureMessage(Exception ex, bool update)
    {
        if (ex is IOException io && (io.HResult & 0xFFFF) is 32 or 33)
            return L["EngineFileInUse"];
        if (ex is UnauthorizedAccessException)
            return L["EnginePermissionDenied"];
        if (ex is IOException)
            return L["EngineDiskError"];
        return update ? L["EngineUpdateFailed"] : L["EngineRestoreFailed"];
    }

    private async Task WaitForDownloadsAsync(CancellationToken ct)
    {
        if (_downloadActive == null) return;
        if (!_downloadActive()) return;
        EngineStatusText.Announce(L["EngineWaiting"]);
        while (_downloadActive())
        {
            await Task.Delay(250, ct);
        }
    }

    private async Task RefreshEngineInfoAsync()
    {
        var target = YtDlpEngineService.GetTargetPath();
        EngineCurrentVersionText.Text = L["EngineCheckingVersion"];
        EngineLocalUpdateText.Visibility = File.Exists(target) ? Visibility.Visible : Visibility.Collapsed;
        EngineLocalUpdateText.Text = L["EngineLocalUpdated"];
        var found = Tools.FindYtDlp();
        if (found == null)
        {
            EngineCurrentVersionText.Text = L["Missing"];
            EngineLocalUpdateText.Visibility = Visibility.Collapsed;
        }
        else
        {
            try
            {
                var version = await YtDlpEngineService.GetCurrentVersionAsync(found);
                EngineCurrentVersionText.Text = string.IsNullOrWhiteSpace(version) ? L["Available"] : version;
            }
            catch
            {
                EngineCurrentVersionText.Text = L["Available"];
            }
        }
        var date = YtDlpEngineService.GetLastUpdateDate(target);
        EngineLastUpdateText.Text = date.HasValue ? date.Value.ToLocalTime().ToString("yyyy-MM-dd") : L["EngineNever"];
        EngineRestoreButton.IsEnabled = File.Exists(YtDlpEngineService.GetBackupPath(target));
    }

    private void BeginEngineOperation()
    {
        _busy = true;
        _engineCts?.Cancel();
        _engineCts?.Dispose();
        _engineCts = new CancellationTokenSource();
        SetUpdateButtonsEnabled(false);
        EngineUpdateButton.IsEnabled = false;
        EngineRestoreButton.IsEnabled = false;
        EngineCancelButton.Visibility = Visibility.Visible;
    }

    private void EndEngineOperation()
    {
        _busy = false;
        if (!IsLoaded) return;
        SetUpdateButtonsEnabled(true);
        EngineUpdateButton.IsEnabled = true;
        EngineCancelButton.Visibility = Visibility.Collapsed;
        var target = YtDlpEngineService.GetTargetPath();
        EngineRestoreButton.IsEnabled = File.Exists(YtDlpEngineService.GetBackupPath(target));
    }

    private void SelectFormat(string key)
    {
        foreach (ComboBoxItem item in FormatCombo.Items)
        {
            if ((item.Tag as string) == key)
            {
                FormatCombo.SelectedItem = item;
                return;
            }
        }
        if (FormatCombo.Items.Count > 0) FormatCombo.SelectedIndex = 0;
    }

    private void ApplyLanguage()
    {
        Title = L["SettingsTitle"];
        HeaderTitle.Text = L["SettingsTitle"];
        HeaderIntro.Text = L["SettingsIntro"];
        SectionGeneralTitle.Text = L["SectionGeneral"];
        LanguageLabel.Text = L["SettingsLanguage"];
        FormatLabel.Text = L["SettingsFormat"];
        ThemeCheck.Content = L["SettingsTheme"];
        ClipboardLinkCaptureCheck.Content = L["SettingsClipboardLinkCapture"];
        AnnounceProgressLabel.Text = L["SettingsAnnounceProgress"];
        ClearClipboardHistoryButton.Content = L["ClearClipboardHistory"];
        SectionFilesTitle.Text = L["SectionFiles"];
        FolderLabel.Text = L["SettingsFolder"];
        BrowseButton.Content = L["Browse"];
        AutoOrganizeCheck.Content = L["SettingsAutoOrganize"];
        AutoOrganizeNote.Text = L["SettingsAutoOrganizeNote"];
        AutoStartCheck.Content = L["SettingsAutoStart"];
        KeepHistoryCheck.Content = L["SettingsKeepHistory"];
        SkipQueueRestoreCheck.Content = L["SettingsRestoreQueue"];
        RunInBackgroundCheck.Content = L["SettingsRunInBackground"];
        RunInBackgroundNote.Text = L["SettingsRunInBackgroundNote"];
        SectionSoundsTitle.Text = L["SoundsSectionTitle"];
        SoundsNoteText.Text = L["SoundsNote"];
        SoundsMasterCheck.Content = L["SoundsMasterEnable"];
        SoundsVolumeLabel.Text = L["SoundsVolumeLabel"];
        SoundsResetButton.Content = L["SoundsResetButton"];
        SoundsStatusText.SetSilently("");
        AutomationProperties.SetName(SoundsMasterCheck, L["SoundsMasterEnable"]);
        AutomationProperties.SetName(SoundsVolumeLabel, L["SoundsVolumeLabel"]);
        AutomationProperties.SetName(SoundsVolumeSlider, L["SoundsVolumeLabel"]);
        AutomationProperties.SetName(SoundsResetButton, L["SoundsResetButton"]);
        SectionUpdatesTitle.Text = L["SectionUpdates"];
        CheckUpdatesCheck.Content = L["SettingsCheckUpdates"];
        CheckUpdatesButton.Content = L["CheckNow"];
        DownloadUpdateButton.Content = L["DownloadUpdate"];
        OpenReleasesButton.Content = L["OpenReleases"];
        OpenRepoButton.Content = L["OpenRepo"];
        GitHubUrlText.Text = L["GitHubRepoLabel"] + " " + AppInfo.GitHubUrl;
        UpdateStatusText.SetSilently(L["UpdateIdle"]);
        UpdateHashText.Text = "";
        UpdateHashText.Visibility = Visibility.Collapsed;
        AutomationProperties.SetName(UpdateHashText, L["UpdateHashLabel"]);
        AutomationProperties.SetHelpText(UpdateHashText, L["UpdateUnsignedWarning"]);
        SectionEngineTitle.Text = L["SectionEngine"];
        EngineCurrentVersionLabel.Text = L["EngineCurrentVersion"];
        EngineLocalUpdateText.Text = L["EngineLocalUpdated"];
        EngineLastUpdateLabel.Text = L["EngineLastUpdate"];
        CookiesBrowserLabel.Text = L["SettingsCookiesBrowser"];
        CookiesBrowserNote.Text = L["SettingsCookiesNote"];
        EngineUpdateButton.Content = L["EngineUpdate"];
        EngineRestoreButton.Content = L["EngineRestore"];
        EngineCancelButton.Content = L["Cancel"];
        EngineStatusText.SetSilently(L["EngineIdle"]);
        SectionComponentsTitle.Text = L["SectionComponents"];
        FFmpegLabel.Text = L["ComponentsFFmpeg"];
        YtDlpLabel.Text = L["ComponentsYtDlp"];
        SaveButton.Content = L["Save"];
        CancelButton.Content = L["Cancel"];

        var previousKey = (FormatCombo.SelectedItem as ComboBoxItem)?.Tag as string;
        FormatCombo.Items.Clear();
        foreach (var (key, locKey) in FormatOptions)
        {
            var item = new ComboBoxItem { Content = L[locKey], Tag = key };
            AutomationProperties.SetName(item, L[locKey]);
            FormatCombo.Items.Add(item);
        }
        SelectFormat(previousKey ?? FormatKey);

        var ffmpeg = Tools.FindFfmpeg();
        FFmpegState.Text = ffmpeg != null ? L["Available"] : L["Missing"];
        FFmpegState.SetResourceReference(TextBlock.ForegroundProperty, ffmpeg != null ? "SuccessBrush" : "WarningBrush");
        FFmpegPath.Text = ffmpeg ?? "—";

        var ytDlp = Tools.FindYtDlp();
        YtDlpState.Text = ytDlp != null ? L["Available"] : L["Missing"];
        YtDlpState.SetResourceReference(TextBlock.ForegroundProperty, ytDlp != null ? "SuccessBrush" : "WarningBrush");
        YtDlpPath.Text = ytDlp ?? "—";

        ComponentsNote.Text = L["FfmpegMissingNote"];
        _ = RefreshEngineInfoAsync();

        AutomationProperties.SetName(LanguageCombo, L["SettingsLanguage"]);
        AutomationProperties.SetName(FormatCombo, L["SettingsFormat"]);
        AutomationProperties.SetName(ThemeCheck, L["SettingsTheme"]);
        AutomationProperties.SetName(FolderTextBox, L["SettingsFolder"]);
        AutomationProperties.SetName(BrowseButton, L["Browse"]);
        AutomationProperties.SetName(AutoOrganizeCheck, L["SettingsAutoOrganize"]);
        AutomationProperties.SetName(AutoStartCheck, L["SettingsAutoStart"]);
        AutomationProperties.SetName(KeepHistoryCheck, L["SettingsKeepHistory"]);
        AutomationProperties.SetName(CheckUpdatesCheck, L["SettingsCheckUpdates"]);
        AutomationProperties.SetName(ClipboardLinkCaptureCheck, L["SettingsClipboardLinkCapture"]);
        AutomationProperties.SetName(AnnounceProgressCombo, L["SettingsAnnounceProgress"]);
        AutomationProperties.SetName(ClearClipboardHistoryButton, L["ClearClipboardHistory"]);
        AutomationProperties.SetName(SkipQueueRestoreCheck, L["SettingsRestoreQueue"]);
        AutomationProperties.SetName(RunInBackgroundCheck, L["SettingsRunInBackground"]);
        AutomationProperties.SetHelpText(RunInBackgroundCheck, L["SettingsRunInBackgroundNote"]);
        AutomationProperties.SetName(SoundEventsTabs, L["SoundsSectionTitle"]);
        AutomationProperties.SetName(CookiesBrowserCombo, L["SettingsCookiesBrowser"]);
        ShowWelcomeButton.Content = L["SettingsShowWelcome"];
        AutomationProperties.SetName(ShowWelcomeButton, L["SettingsShowWelcome"]);
        AutomationProperties.SetName(CheckUpdatesButton, L["CheckNow"]);
        AutomationProperties.SetName(DownloadUpdateButton, L["DownloadUpdate"]);
        AutomationProperties.SetName(OpenReleasesButton, L["OpenReleases"]);
        AutomationProperties.SetName(OpenRepoButton, L["OpenRepo"] + " — " + AppInfo.GitHubUrl);
        AutomationProperties.SetName(SaveButton, L["Save"]);
        AutomationProperties.SetName(CancelButton, L["Cancel"]);
        AutomationProperties.SetName(EngineUpdateButton, L["EngineUpdate"]);
        AutomationProperties.SetName(EngineRestoreButton, L["EngineRestore"]);
        AutomationProperties.SetName(EngineCancelButton, L["Cancel"]);

        AnnounceProgressCombo.Items.Clear();
        AnnounceProgressCombo.Items.Add(new ComboBoxItem { Content = L["AnnounceEvery10"], Tag = "every10" });
        AnnounceProgressCombo.Items.Add(new ComboBoxItem { Content = L["AnnounceEvery25"], Tag = "every25" });
        AnnounceProgressCombo.Items.Add(new ComboBoxItem { Content = L["AnnounceCompleteOnly"], Tag = "completeOnly" });
        SelectTaggedItem(AnnounceProgressCombo, AnnounceProgress);

        CookiesBrowserCombo.Items.Clear();
        CookiesBrowserCombo.Items.Add(new ComboBoxItem { Content = L["None"], Tag = "none" });
        CookiesBrowserCombo.Items.Add(new ComboBoxItem { Content = "Microsoft Edge", Tag = "edge" });
        CookiesBrowserCombo.Items.Add(new ComboBoxItem { Content = "Google Chrome", Tag = "chrome" });
        CookiesBrowserCombo.Items.Add(new ComboBoxItem { Content = "Mozilla Firefox", Tag = "firefox" });
        SelectTaggedItem(CookiesBrowserCombo, CookiesBrowser);
    }

    private static void SelectTaggedItem(ComboBox combo, string tag)
    {
        combo.SelectedItem = combo.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(item => string.Equals(item.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
            ?? combo.Items.OfType<ComboBoxItem>().FirstOrDefault();
    }

    private void ClearClipboardHistory_Click(object sender, RoutedEventArgs e)
    {
        _clearClipboardHistory();
        UpdateStatusText.Announce(L["ClipboardHistoryCleared"]);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            L.Language = _originalLanguage;
            DialogResult = false;
        }
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        BeginUpdateOperation();
        UpdateStatusText.Announce(L["CheckingUpdates"]);
        try
        {
            var info = await _updateService.CheckAsync(_updateCts?.Token ?? CancellationToken.None);
            if (_updateCts?.IsCancellationRequested == true || !IsLoaded) return;
            _lastUpdate = info;
            if (info.HasError)
            {
                var detail = info.Error == "no-release" ? L["UpdateNoRelease"] :
                    info.Error == "rate-limit" ? L["UpdateRateLimited"] : (info.Error ?? "");
                UpdateStatusText.Announce(L.Format("UpdateCheckFailed", detail));
                DownloadUpdateButton.Visibility = Visibility.Collapsed;
            }
            else if (info.UpdateAvailable)
            {
                UpdateStatusText.Announce(L.Format("UpdateAvailable", info.LatestVersion, info.CurrentVersion));
                DownloadUpdateButton.Content = info.InstallerDownloadUrl != null ? L["DownloadUpdate"] : L["OpenInBrowser"];
                AutomationProperties.SetName(DownloadUpdateButton, DownloadUpdateButton.Content?.ToString() ?? L["DownloadUpdate"]);
                DownloadUpdateButton.Visibility = Visibility.Visible;
            }
            else
            {
                UpdateStatusText.Announce(L.Format("UpdateUpToDate", info.CurrentVersion));
                DownloadUpdateButton.Visibility = Visibility.Collapsed;
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (IsLoaded) UpdateStatusText.Announce(L.Format("UpdateCheckFailed", ex.Message));
        }
        finally
        {
            EndUpdateOperation();
        }
    }

    private async void DownloadUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _lastUpdate == null) return;
        var info = _lastUpdate;
        if (string.IsNullOrWhiteSpace(info.InstallerDownloadUrl))
        {
            OpenUrl(info.ReleaseUrl);
            return;
        }

        BeginUpdateOperation();
        UpdateStatusText.Announce(L["DownloadingUpdateIndeterminate"]);
        try
        {
            var version = string.IsNullOrWhiteSpace(info.LatestVersion) ? "latest" : info.LatestVersion;
            foreach (var c in Path.GetInvalidFileNameChars()) version = version.Replace(c, '_');
            var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            var destination = Path.Combine(downloads, $"EasyDownload-Setup-{version}.exe");
            var lastPct = -100;
            var progress = new Progress<(long Received, long? Total)>(p =>
            {
                if (_updateCts?.IsCancellationRequested == true || !IsLoaded) return;
                if (p.Total is > 0)
                {
                    var pct = (int)Math.Min(100, p.Received * 100 / p.Total.Value);
                    UpdateStatusText.SetSilently(L.Format("DownloadingUpdate", pct));
                    if (pct >= lastPct + 25)
                    {
                        lastPct = pct;
                        UpdateStatusText.RaiseLiveRegionChanged();
                    }
                }
            });
            await _updateService.DownloadFileAsync(info.InstallerDownloadUrl, destination, progress, _updateCts?.Token ?? CancellationToken.None);
            if (_updateCts?.IsCancellationRequested == true || !IsLoaded) return;

            if (string.IsNullOrWhiteSpace(info.ChecksumDownloadUrl))
                throw new InvalidOperationException(L["UpdateChecksumMissing"]);
            var checksumPath = Path.Combine(downloads, $"SHA256SUMS-{version}.txt");
            await _updateService.DownloadFileAsync(info.ChecksumDownloadUrl, checksumPath, null, _updateCts?.Token ?? CancellationToken.None);
            if (_updateCts?.IsCancellationRequested == true || !IsLoaded) return;
            var checksumText = await File.ReadAllTextAsync(checksumPath, _updateCts?.Token ?? CancellationToken.None);
            var expectedHash = UpdateService.ParseExpectedSha256(checksumText, Path.GetFileName(destination));
            if (string.IsNullOrWhiteSpace(expectedHash))
                throw new InvalidOperationException(L["UpdateChecksumMissing"]);
            var actualHash = UpdateService.ComputeSha256(destination);
            if (!UpdateService.VerifySha256(destination, expectedHash))
            {
                try { File.Delete(destination); } catch { }
                UpdateHashText.Text = L.Format("UpdateSha256", actualHash) + "\n" + L["UpdateUnsignedWarning"];
                UpdateHashText.Visibility = Visibility.Visible;
                AutomationProperties.SetName(UpdateHashText, L["UpdateHashLabel"] + " " + actualHash);
                UpdateStatusText.Announce(L.Format("UpdateHashMismatch", destination));
                MessageBox.Show(this, L.Format("UpdateHashMismatch", destination), L["CheckUpdatesTitle"], MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            UpdateHashText.Text = L.Format("UpdateSha256", actualHash) + "\n" + L["UpdateUnsignedWarning"];
            UpdateHashText.Visibility = Visibility.Visible;
            AutomationProperties.SetName(UpdateHashText, L["UpdateHashLabel"] + " " + actualHash + " " + L["UpdateUnsignedWarning"]);
            UpdateStatusText.Announce(L["UpdateReadyToInstall"]);
            if (Owner is MainWindow mainWindow)
                await mainWindow.InstallVerifiedUpdateAsync(info, destination, this);
            else
                OpenUrl(info.ReleaseUrl);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (IsLoaded) UpdateStatusText.Announce(L.Format("UpdateDownloadFailed", ex.Message));
        }
        finally
        {
            EndUpdateOperation();
        }
    }

    private void BeginUpdateOperation()
    {
        _busy = true;
        _updateCts?.Cancel();
        _updateCts?.Dispose();
        _updateCts = new CancellationTokenSource();
        SetUpdateButtonsEnabled(false);
    }

    private void EndUpdateOperation()
    {
        _busy = false;
        if (!IsLoaded) return;
        SetUpdateButtonsEnabled(true);
        if (_lastUpdate?.InstallerDownloadUrl != null)
            DownloadUpdateButton.Content = L["DownloadUpdate"];
        else if (_lastUpdate?.UpdateAvailable == true)
            DownloadUpdateButton.Content = L["OpenInBrowser"];
        AutomationProperties.SetName(DownloadUpdateButton, DownloadUpdateButton.Content?.ToString() ?? L["DownloadUpdate"]);
    }

    private void SetUpdateButtonsEnabled(bool enabled)
    {
        CheckUpdatesButton.IsEnabled = enabled;
        OpenReleasesButton.IsEnabled = enabled;
        OpenRepoButton.IsEnabled = enabled;
        DownloadUpdateButton.IsEnabled = enabled && _lastUpdate?.UpdateAvailable == true;
    }

    private void OpenReleases_Click(object sender, RoutedEventArgs e) => OpenUrl(AppInfo.ReleasesUrl);
    private void OpenRepo_Click(object sender, RoutedEventArgs e) => OpenUrl(AppInfo.GitHubUrl);

    private void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            MessageBox.Show(this, L["OpenReleaseError"] + "\n" + url, L["CheckUpdatesTitle"], MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (DialogResult != true)
            L.Language = _originalLanguage;
        try { _updateCts?.Cancel(); _updateCts?.Dispose(); } catch { }
        try { _engineCts?.Cancel(); _engineCts?.Dispose(); } catch { }
        base.OnClosed(e);
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = L["SettingsFolder"],
            InitialDirectory = Directory.Exists(FolderTextBox.Text)
                ? FolderTextBox.Text
                : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        };
        if (dialog.ShowDialog(this) == true)
            FolderTextBox.Text = dialog.FolderName;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var folder = FolderTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(folder))
            folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

        SelectedLanguage = LanguageCombo.SelectedIndex == 0 ? AppLanguage.Arabic : AppLanguage.English;
        FolderPath = folder;
        AutoOrganizeByCategory = AutoOrganizeCheck.IsChecked == true;
        AutoStart = AutoStartCheck.IsChecked == true;
        KeepHistory = KeepHistoryCheck.IsChecked == true;
        CheckUpdates = CheckUpdatesCheck.IsChecked == true;
        ClipboardLinkCapture = ClipboardLinkCaptureCheck.IsChecked == true;
        DarkTheme = ThemeCheck.IsChecked == true;
        FormatKey = (FormatCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "best";
        AnnounceProgress = (AnnounceProgressCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "every10";
        CookiesBrowser = (CookiesBrowserCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "none";
        SkipQueueRestore = SkipQueueRestoreCheck.IsChecked == true;
        RunInBackground = RunInBackgroundCheck.IsChecked == true;
        SoundsSettings = SoundService.Normalize(_soundDraft);
        DialogResult = true;
    }

    private void BuildSoundRows()
    {
        SoundEventsTabs.Items.Clear();
        _soundRows.Clear();
        var secondaryStyle = (Style)FindResource("SecondaryButton");

        foreach (var ev in SoundService.AllEvents)
        {
            var eventLabel = L[SoundService.GetEventLocalizationKey(ev)];
            var row = new Grid { Margin = new Thickness(8, 10, 8, 10) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var enabled = new CheckBox
            {
                Content = eventLabel,
                VerticalAlignment = VerticalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            enabled.SetResourceReference(Control.ForegroundProperty, "TextBrush");
            AutomationProperties.SetName(enabled, eventLabel);
            Grid.SetColumn(enabled, 0);
            row.Children.Add(enabled);

            var combo = new ComboBox
            {
                Margin = new Thickness(8, 0, 8, 0),
                MinHeight = 34,
                VerticalAlignment = VerticalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            combo.Items.Add(new ComboBoxItem { Content = L["SoundsNoneOption"], Tag = SoundService.NoneId });
            foreach (var preset in SoundService.Presets)
                combo.Items.Add(new ComboBoxItem { Content = L[preset.LocKey], Tag = preset.Id });
            combo.Items.Add(new ComboBoxItem { Content = L["SoundsCustomOption"], Tag = SoundService.CustomId });
            AutomationProperties.SetName(combo, eventLabel);
            Grid.SetColumn(combo, 1);
            row.Children.Add(combo);

            var test = new Button
            {
                Content = L["SoundsTestButton"],
                Style = secondaryStyle,
                MinWidth = 0,
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(test, L["SoundsTestButton"] + " - " + eventLabel);
            Grid.SetColumn(test, 2);
            row.Children.Add(test);

            var browse = new Button
            {
                Content = L["SoundsBrowseButton"],
                Style = secondaryStyle,
                MinWidth = 0,
                Padding = new Thickness(12, 6, 12, 6),
                VerticalAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(browse, L["SoundsBrowseButton"] + " - " + eventLabel);
            Grid.SetColumn(browse, 3);
            row.Children.Add(browse);

            enabled.Checked += (_, _) => OnSoundEnabledChanged(ev);
            enabled.Unchecked += (_, _) => OnSoundEnabledChanged(ev);
            combo.SelectionChanged += (_, _) => OnSoundSelectionChanged(ev);
            test.Click += (_, _) =>
            {
                var cfg = _soundDraft.GetOrCreate(ev);
                SoundService.Instance.Preview(cfg.SoundId, cfg.CustomPath, _soundDraft.Volume);
            };
            browse.Click += (_, _) => PickCustomSound(ev);

            _soundRows[ev] = (enabled, combo, test, browse);
            var tab = new TabItem { Header = eventLabel, Content = row };
            AutomationProperties.SetName(tab, eventLabel);
            SoundEventsTabs.Items.Add(tab);
        }
        if (SoundEventsTabs.Items.Count > 0) SoundEventsTabs.SelectedIndex = 0;
    }

    private void SyncSoundControls()
    {
        _soundUiReady = false;
        SoundsMasterCheck.IsChecked = _soundDraft.Enabled;
        SoundsVolumeSlider.Value = _soundDraft.Volume;
        SoundsVolumeValue.Text = _soundDraft.Volume + "%";
        foreach (var ev in SoundService.AllEvents)
            UpdateSoundRow(ev);
        _soundUiReady = true;
    }

    private void UpdateSoundRow(AppSoundEvent ev)
    {
        if (!_soundRows.TryGetValue(ev, out var row)) return;
        var cfg = _soundDraft.GetOrCreate(ev);
        row.Enabled.IsChecked = cfg.Enabled;
        var target = row.Combo.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(item => string.Equals(item.Tag as string, cfg.SoundId, StringComparison.OrdinalIgnoreCase))
            ?? row.Combo.Items.OfType<ComboBoxItem>().First();
        row.Combo.SelectedItem = target;
        row.Browse.Visibility = string.Equals(cfg.SoundId, SoundService.CustomId, StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void OnSoundEnabledChanged(AppSoundEvent ev)
    {
        if (!_soundUiReady) return;
        if (!_soundRows.TryGetValue(ev, out var row)) return;
        _soundDraft.GetOrCreate(ev).Enabled = row.Enabled.IsChecked == true;
    }

    private void OnSoundSelectionChanged(AppSoundEvent ev)
    {
        if (!_soundUiReady) return;
        if (!_soundRows.TryGetValue(ev, out var row)) return;
        var cfg = _soundDraft.GetOrCreate(ev);
        var tag = (row.Combo.SelectedItem as ComboBoxItem)?.Tag as string ?? SoundService.NoneId;
        cfg.SoundId = tag;
        if (tag == SoundService.CustomId && (string.IsNullOrWhiteSpace(cfg.CustomPath) || !File.Exists(cfg.CustomPath)))
        {
            PickCustomSound(ev);
            return;
        }
        row.Browse.Visibility = tag == SoundService.CustomId ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PickCustomSound(AppSoundEvent ev)
    {
        if (!_soundRows.TryGetValue(ev, out var row)) return;
        var cfg = _soundDraft.GetOrCreate(ev);
        var dialog = new OpenFileDialog
        {
            Title = L["SoundsBrowseButton"],
            Filter = L["SoundsCustomFilter"],
            CheckFileExists = true,
            Multiselect = false
        };
        if (!string.IsNullOrWhiteSpace(cfg.CustomPath) && File.Exists(cfg.CustomPath))
        {
            try { dialog.InitialDirectory = Path.GetDirectoryName(cfg.CustomPath); } catch { }
        }
        if (dialog.ShowDialog(this) == true)
        {
            cfg.SoundId = SoundService.CustomId;
            cfg.CustomPath = dialog.FileName;
            _soundUiReady = false;
            UpdateSoundRow(ev);
            _soundUiReady = true;
        }
        else if (string.Equals(cfg.SoundId, SoundService.CustomId, StringComparison.OrdinalIgnoreCase) &&
                 (string.IsNullOrWhiteSpace(cfg.CustomPath) || !File.Exists(cfg.CustomPath)))
        {
            cfg.SoundId = SoundService.NoneId;
            _soundUiReady = false;
            UpdateSoundRow(ev);
            _soundUiReady = true;
        }
    }

    private void SoundsControl_Changed(object sender, RoutedEventArgs e)
    {
        if (!_soundUiReady) return;
        _soundDraft.Enabled = SoundsMasterCheck.IsChecked == true;
    }

    private void SoundsVolume_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_soundUiReady) return;
        _soundDraft.Volume = (int)Math.Round(SoundsVolumeSlider.Value);
        SoundsVolumeValue.Text = _soundDraft.Volume + "%";
    }

    private void SoundsVolume_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (!_soundUiReady) return;
        var message = L.Format("SoundsVolumeAnnounce", _soundDraft.Volume);
        AutomationProperties.SetName(SoundsVolumeSlider, message);
        SoundsStatusText.Announce(message);
    }

    private void SoundsReset_Click(object sender, RoutedEventArgs e)
    {
        _soundDraft = SoundService.CreateDefaultSettings();
        SyncSoundControls();
        SoundsStatusText.Announce(L["SoundsResetDone"]);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        L.Language = _originalLanguage;
        DialogResult = false;
    }

    private void ShowWelcome_Click(object sender, RoutedEventArgs e)
    {
        var language = LanguageCombo.SelectedIndex == 0 ? AppLanguage.Arabic : AppLanguage.English;
        var welcome = new WelcomeWindow(language) { Owner = this };
        welcome.ShowDialog();
        LanguageCombo.SelectedIndex = welcome.SelectedLanguage == AppLanguage.Arabic ? 0 : 1;
    }
}
