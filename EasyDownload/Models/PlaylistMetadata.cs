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
    public double? DurationSeconds { get; set; }
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectionStateText)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectionMark)));
        }
    }
    public string DurationText => DurationSeconds is double d && d > 0
        ? TimeSpan.FromSeconds(d).ToString(d >= 3600 ? @"h\:mm\:ss" : @"m\:ss")
        : Services.AppLocalization.Instance["DurationUnavailable"];
    public string AccessibleName => Services.AppLocalization.Instance.Format("PlaylistItemAccessible",
        Number, TotalCount, Name, DurationText);
    public string SelectionStateText => Services.AppLocalization.Instance[_isSelected ? "Selected" : "NotSelected"];
    public string SelectionMark => _isSelected ? "✔" : "☐";
    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed class PlaylistMetadata
{
    public string Name { get; init; } = "";
    public bool IsPlaylist { get; init; }
    public List<PlaylistEntry> Entries { get; init; } = new();
    public int VideoCount => Entries.Count;
    public int KnownDurationCount => Entries.Count(entry => entry.DurationSeconds is > 0);
    public long EstimateSizeBytes(string formatKey)
    {
        var bytesPerSecond = formatKey is "mp3" or "m4a" or "wav" or "audio" ? 130_000 : 1_000_000;
        return (long)Entries.Sum(entry => (entry.DurationSeconds ?? 0) * bytesPerSecond);
    }

    public static string BuildPlaylistItems(IEnumerable<PlaylistEntry> entries)
        => string.Join(",", entries.Where(entry => entry.IsSelected).Select(entry => entry.Number));
}
