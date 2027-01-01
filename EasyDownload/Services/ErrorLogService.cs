using System.IO;
using System.Text;
using System.Text.Json;
using EasyDownload.Models;

namespace EasyDownload.Services;

/// <summary>Thread-safe persistent error log storage for user review and text export.</summary>
public sealed class ErrorLogService
{
    private const int MaxEntries = 500;
    private const int RetentionDays = 14;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static ErrorLogService Instance { get; } = new(DefaultLogDirectory);

    public static string DefaultLogDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EasyDownload", "logs");

    private readonly object _lock = new();
    private readonly string _logDirectory;
    private readonly string _jsonPath;
    private readonly List<ErrorLogEntry> _entries = [];
    private bool _loaded;

    public event Action<ErrorLogEntry>? EntryAdded;
    public event Action? LogsCleared;

    public string LogDirectory => _logDirectory;

    public ErrorLogService(string logDirectory)
    {
        _logDirectory = logDirectory;
        _jsonPath = Path.Combine(logDirectory, "error-history.json");
    }

    public int ErrorCount
    {
        get
        {
            lock (_lock)
            {
                EnsureLoaded();
                return _entries.Count(e => e.Level == ErrorLogLevel.Error);
            }
        }
    }

    public int TotalCount
    {
        get
        {
            lock (_lock)
            {
                EnsureLoaded();
                return _entries.Count;
            }
        }
    }

    public void Log(ErrorLogLevel level, string source, string title, string message, string technicalDetails = "", string url = "")
    {
        var entry = new ErrorLogEntry
        {
            Id = Guid.NewGuid().ToString("N"),
            Timestamp = DateTimeOffset.Now,
            Level = level,
            Source = (source ?? "").Trim(),
            Title = (title ?? "").Trim(),
            Message = (message ?? "").Trim(),
            TechnicalDetails = (technicalDetails ?? "").Trim(),
            Url = (url ?? "").Trim()
        };

        lock (_lock)
        {
            EnsureLoaded();
            _entries.Insert(0, entry);
            if (_entries.Count > MaxEntries)
                _entries.RemoveRange(MaxEntries, _entries.Count - MaxEntries);
            SaveJsonUnsafe();
            AppendDailyTextUnsafe(entry);
        }

        EntryAdded?.Invoke(entry);
    }

    public void LogError(string source, string title, string message, string technicalDetails = "", string url = "")
        => Log(ErrorLogLevel.Error, source, title, message, technicalDetails, url);

    public void LogWarning(string source, string title, string message, string technicalDetails = "", string url = "")
        => Log(ErrorLogLevel.Warning, source, title, message, technicalDetails, url);

    public void LogException(Exception exception, string source, string title = "", string url = "", string friendlyMessage = "")
    {
        var msg = string.IsNullOrWhiteSpace(friendlyMessage) ? exception.Message : friendlyMessage;
        var heading = string.IsNullOrWhiteSpace(title) ? exception.GetType().Name : title;
        Log(ErrorLogLevel.Error, source, heading, msg, exception.ToString(), url);
    }

    public IReadOnlyList<ErrorLogEntry> GetEntries()
    {
        lock (_lock)
        {
            EnsureLoaded();
            return _entries.ToList();
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            EnsureLoaded();
            _entries.Clear();
            try
            {
                Directory.CreateDirectory(_logDirectory);
                AtomicFile.WriteAllText(_jsonPath, "[]");
                foreach (var file in Directory.EnumerateFiles(_logDirectory, "*.log"))
                {
                    try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        LogsCleared?.Invoke();
    }

    public void ExportText(string destinationPath)
    {
        IReadOnlyList<ErrorLogEntry> snapshot = GetEntries();
        var sb = new StringBuilder();
        sb.AppendLine($"Easy Download — Error Log Export ({DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz})");
        sb.AppendLine($"Version: {AppInfo.Version}");
        sb.AppendLine($"Entries: {snapshot.Count}");
        sb.AppendLine(new string('=', 72));
        sb.AppendLine();
        foreach (var entry in snapshot)
        {
            sb.AppendLine(FormatEntry(entry));
            sb.AppendLine(new string('-', 72));
            sb.AppendLine();
        }
        var dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
        AtomicFile.WriteAllText(destinationPath, sb.ToString(), Encoding.UTF8);
    }

    public static string FormatEntry(ErrorLogEntry entry)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"[{entry.Timestamp:yyyy-MM-dd HH:mm:ss zzz}] [{entry.Level}] [{entry.Source}]");
        if (!string.IsNullOrWhiteSpace(entry.Title)) sb.AppendLine($"Title: {entry.Title}");
        if (!string.IsNullOrWhiteSpace(entry.Url)) sb.AppendLine($"URL: {entry.Url}");
        if (!string.IsNullOrWhiteSpace(entry.Message)) sb.AppendLine($"Message: {entry.Message}");
        if (!string.IsNullOrWhiteSpace(entry.TechnicalDetails))
        {
            sb.AppendLine("Details:");
            sb.AppendLine(entry.TechnicalDetails);
        }
        return sb.ToString().TrimEnd();
    }

    public void TrimOldDailyLogs()
    {
        try
        {
            if (!Directory.Exists(_logDirectory)) return;
            var cutoff = DateTime.UtcNow.AddDays(-RetentionDays);
            foreach (var file in Directory.EnumerateFiles(_logDirectory, "*.log"))
                if (File.GetCreationTimeUtc(file) < cutoff) File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            if (!File.Exists(_jsonPath)) return;
            var text = AtomicFile.ReadAllTextWithBackup(_jsonPath, out _);
            if (text is null) return;
            var items = JsonSerializer.Deserialize<List<ErrorLogEntry>>(text);
            if (items != null)
            {
                _entries.Clear();
                _entries.AddRange(items.OrderByDescending(e => e.Timestamp).Take(MaxEntries));
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Keep the corrupt file for inspection instead of silently discarding it.
            try
            {
                var corrupt = _jsonPath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                if (File.Exists(_jsonPath) && !File.Exists(corrupt)) File.Copy(_jsonPath, corrupt);
            }
            catch { }
        }
    }

    private void SaveJsonUnsafe()
    {
        try
        {
            Directory.CreateDirectory(_logDirectory);
            AtomicFile.WriteAllText(_jsonPath, JsonSerializer.Serialize(_entries, JsonOptions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
        }
    }

    private void AppendDailyTextUnsafe(ErrorLogEntry entry)
    {
        try
        {
            Directory.CreateDirectory(_logDirectory);
            var logPath = Path.Combine(_logDirectory, $"easy-download-{entry.Timestamp.ToLocalTime():yyyy-MM-dd}.log");
            File.AppendAllText(logPath, FormatEntry(entry) + Environment.NewLine + Environment.NewLine);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
