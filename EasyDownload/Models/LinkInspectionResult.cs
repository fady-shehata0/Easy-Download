using EasyDownload.Services;

namespace EasyDownload.Models;

public enum LinkKind
{
    DirectFile,
    Media,
    Playlist
}

/// <summary>Result of inspecting/verifying a link before choosing format and starting a download.</summary>
public sealed class LinkInspectionResult
{
    public required Uri Uri { get; init; }
    public LinkKind Kind { get; init; }
    public string DisplayName { get; init; } = "";
    public string Extension { get; init; } = "";
    public string MimeType { get; init; } = "";
    public string SourceHost { get; init; } = "";
    public long? FileSizeBytes { get; init; }
    public double? DurationSeconds { get; init; }
    public bool? SupportsResume { get; init; }
    public FileCategory Category { get; init; } = FileCategory.Other;
    public PlaylistMetadata? Playlist { get; init; }
    public List<int> AvailableVideoHeights { get; init; } = [];
    public string? Warning { get; init; }

    public bool IsDirectFile => Kind == LinkKind.DirectFile;
    public bool IsMedia => Kind == LinkKind.Media;
    public bool IsPlaylist => Kind == LinkKind.Playlist && Playlist is { VideoCount: > 1 };
}
