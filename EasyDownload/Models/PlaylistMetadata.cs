using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace EasyDownload.Models;

public sealed class PlaylistEntry : INotifyPropertyChanged
{
    private bool _isSelected;
    public int Number { get; init; }
    public int TotalCount { get; init; }
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public double? DurationSeconds { get; init; }
    public bool IsSelected
    {
        get => _isSelected;
        set { if (_isSelected == value) return; _isSelected = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected))); }
    }
    public string DurationText => DurationSeconds is double d && d > 0
        ? TimeSpan.FromSeconds(d).ToString(d >= 3600 ? @"h\:mm\:ss" : @"m\:ss")
        : Services.AppLocalization.Instance["Unknown"];
    public string AccessibleSummary => $"{Number} — {Name} — {DurationText}";
    public string AccessibleName => Services.AppLocalization.Instance.Format("PlaylistItemAccessible",
        Number, TotalCount, Name, DurationText);
    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed class PlaylistMetadata
{
    public string Name { get; init; } = "";
    public bool IsPlaylist { get; init; }
    public List<PlaylistEntry> Entries { get; init; } = new();
    public int VideoCount => Entries.Count;
    public long EstimatedSizeBytes => (long)Entries.Sum(e => (e.DurationSeconds ?? 0) * 1_000_000);
}
