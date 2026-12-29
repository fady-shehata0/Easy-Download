using System.IO;

namespace EasyDownload.Services;

/// <summary>Locates helper executables (yt-dlp, ffmpeg) bundled beside the app or available on the machine.</summary>
public static class Tools
{
    public static string? FindYtDlp() => FindTool("yt-dlp.exe");

    public static string? FindFfmpeg() => FindTool("ffmpeg.exe");

    public static string? FindTool(string exeName)
    {
        foreach (var dir in CandidateDirectories())
        {
            try
            {
                var candidate = Path.Combine(dir, exeName);
                if (File.Exists(candidate)) return candidate;
            }
            catch { }
        }
        return null;
    }

    private static IEnumerable<string> CandidateDirectories()
    {
        yield return AppContext.BaseDirectory;

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        yield return Path.Combine(local, "EasyDownload", "tools");
        // Legacy folder from older versions.
        yield return Path.Combine(local, "SimpleDownloader", "tools");

        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var p in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (string.IsNullOrWhiteSpace(p)) continue;
            yield return p.Trim('"');
        }
    }
}
