using System.ComponentModel;
using System.Runtime.CompilerServices;
using EasyDownload.Services;

namespace EasyDownload.Models;

public enum JobState { Queued, Resolving, Downloading, Paused, Completed, Failed, Canceled }

public sealed class DownloadJob : INotifyPropertyChanged
{
    private string _url = "";
    private string _name = "";
    private string _status = "";
    private JobState _state = JobState.Queued;
    private double _progress;
    private string _progressText = "0%";
    private string _downloadedText = "";
    private string _remainingText = "";
    private string _speedText = "";
    private string _outputFolder = "";
    private string _filePath = "";
    private string _error = "";
    private string _technicalError = "";
    private string _formatKey = "best";
    private string _formatLabel = "";
    private FileCategory _category = FileCategory.Other;
    private string _categoryLabel = "";
    private string _customFileName = "";
    private string _detectedMime = "";
    private bool _isDirectFile;
    private long _bytesReceived;
    private long _totalBytes;
    private long? _expectedBytes;
    private string _playlistItems = "";
    private bool _playlistMode;
    private string _cookiesBrowser = "none";
    private DateTime _lastStatusRaise = DateTime.MinValue;

    public Guid Id { get; } = Guid.NewGuid();
    public string Url { get => _url; set => Set(ref _url, value); }
    public string Name { get => _name; set => Set(ref _name, value); }
    public string Status { get => _status; set => Set(ref _status, value); }
    public JobState State { get => _state; set => Set(ref _state, value); }
    public double Progress { get => _progress; set => Set(ref _progress, value); }
    public string ProgressText { get => _progressText; set => Set(ref _progressText, value); }
    public string DownloadedText { get => _downloadedText; set => Set(ref _downloadedText, value); }
    public string RemainingText { get => _remainingText; set => Set(ref _remainingText, value); }
    public string SpeedText { get => _speedText; set => Set(ref _speedText, value); }
    public string OutputFolder { get => _outputFolder; set => Set(ref _outputFolder, value); }
    public string FilePath { get => _filePath; set => Set(ref _filePath, value); }
    public string Error { get => _error; set => Set(ref _error, value); }
    public string TechnicalError { get => _technicalError; set => Set(ref _technicalError, value); }
    public string FormatKey { get => _formatKey; set => Set(ref _formatKey, value); }
    public string FormatLabel { get => _formatLabel; set => Set(ref _formatLabel, value); }
    public FileCategory Category
    {
        get => _category;
        set
        {
            if (_category == value) return;
            _category = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Category)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CategoryIcon)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RowName)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AccessibleSummary)));
        }
    }
    public string CategoryLabel { get => _categoryLabel; set => Set(ref _categoryLabel, value); }
    public string CategoryIcon => FileCategorizer.GetIcon(_category);
    public string CustomFileName { get => _customFileName; set => Set(ref _customFileName, value); }
    public string DetectedMime { get => _detectedMime; set => Set(ref _detectedMime, value); }
    public bool IsDirectFile { get => _isDirectFile; set => Set(ref _isDirectFile, value); }
    public long BytesReceived { get => _bytesReceived; set => Set(ref _bytesReceived, value); }
    public long TotalBytes { get => _totalBytes; set => Set(ref _totalBytes, value); }
    public long? ExpectedBytes { get => _expectedBytes; set => Set(ref _expectedBytes, value); }
    public string PlaylistItems { get => _playlistItems; set => Set(ref _playlistItems, value); }
    public bool PlaylistMode { get => _playlistMode; set => Set(ref _playlistMode, value); }
    public string CookiesBrowser { get => _cookiesBrowser; set => Set(ref _cookiesBrowser, value); }

    public CancellationTokenSource? Cts { get; set; }
    public bool PauseRequested { get; set; }
    public string? ResumeETag { get; set; }
    public DateTimeOffset? ResumeLastModified { get; set; }

    public string RowName
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Name)) parts.Add(Name);
            if (!string.IsNullOrWhiteSpace(CategoryLabel)) parts.Add(CategoryLabel);
            if (!string.IsNullOrWhiteSpace(FormatLabel)) parts.Add(FormatLabel);
            return string.Join(" — ", parts);
        }
    }
    public string RemoveLabel => Services.AppLocalization.Instance["RemoveFromList"];

    public string RowStatus
    {
        get
        {
            var L = Services.AppLocalization.Instance;
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Status)) parts.Add(Status);
            if (State is JobState.Downloading or JobState.Paused)
            {
                if (!string.IsNullOrWhiteSpace(ProgressText)) parts.Add(L["ProgressLabel"] + " " + ProgressText);
                if (!string.IsNullOrWhiteSpace(DownloadedText)) parts.Add(L["DownloadedLabel"] + " " + DownloadedText);
                if (!string.IsNullOrWhiteSpace(RemainingText)) parts.Add(L["RemainingLabel"] + " " + RemainingText);
                if (!string.IsNullOrWhiteSpace(SpeedText)) parts.Add(L["SpeedLabel"] + " " + SpeedText);
            }
            return string.Join(" — ", parts);
        }
    }

    /// <summary>Full spoken summary used by the download list rows and status announcements.</summary>
    public string AccessibleSummary
    {
        get
        {
            var L = Services.AppLocalization.Instance;
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Name)) parts.Add(Name);
            if (!string.IsNullOrWhiteSpace(CategoryLabel)) parts.Add(L["CategoryLabel"] + " " + CategoryLabel);
            if (!string.IsNullOrWhiteSpace(FormatLabel)) parts.Add(L["FormatLabel"] + " " + FormatLabel);
            if (!string.IsNullOrWhiteSpace(Status)) parts.Add(Status);
            if (State == JobState.Downloading || State == JobState.Paused)
            {
                if (!string.IsNullOrWhiteSpace(ProgressText)) parts.Add(L["ProgressLabel"] + " " + ProgressText);
                if (!string.IsNullOrWhiteSpace(DownloadedText)) parts.Add(L["DownloadedLabel"] + " " + DownloadedText);
                if (!string.IsNullOrWhiteSpace(RemainingText)) parts.Add(L["RemainingLabel"] + " " + RemainingText);
                if (!string.IsNullOrWhiteSpace(SpeedText)) parts.Add(L["SpeedLabel"] + " " + SpeedText);
            }
            return string.Join(" — ", parts);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        if (name is nameof(Name) or nameof(FormatLabel) or nameof(CategoryLabel))
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RowName)));
        if (name is nameof(Status) or nameof(ProgressText) or nameof(DownloadedText) or nameof(RemainingText) or nameof(SpeedText) or nameof(State))
        {
            var now = DateTime.UtcNow;
            if (name == nameof(State) || State is JobState.Completed or JobState.Failed or JobState.Canceled ||
                now - _lastStatusRaise >= TimeSpan.FromSeconds(1))
            {
                _lastStatusRaise = now;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RowStatus)));
            }
        }
        if (name is not nameof(AccessibleSummary))
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AccessibleSummary)));
    }
}
