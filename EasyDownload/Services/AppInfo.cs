using System.Reflection;

namespace EasyDownload.Services;

/// <summary>Single source of truth for app identity, version and official links.</summary>
public static class AppInfo
{
    public static string Version { get; } = GetAssemblyVersion();
    public const string GitHubOwner = "fady-shehata0";
    public const string GitHubRepo = "Easy-Download";
    public const string GitHubUrl = "https://github.com/" + GitHubOwner + "/" + GitHubRepo;
    public const string ReleasesUrl = GitHubUrl + "/releases";
    public const string IssuesUrl = GitHubUrl + "/issues";
    public const string LatestReleaseApi = "https://api.github.com/repos/" + GitHubOwner + "/" + GitHubRepo + "/releases/latest";
    public const string ReleasesApi = "https://api.github.com/repos/" + GitHubOwner + "/" + GitHubRepo + "/releases";

    public const string DeveloperNameAr = "فادي شحاته";
    public const string DeveloperNameEn = "Fady Shehata";
    public const string BlogUrl = "https://eng-fadyshehata.blogspot.com/";
    public const string FacebookUrl = "https://fb.com/fady.shehata.eg";
    public const string TelegramUrl = "https://t.me/fady_shehata";
    public const string YouTubeUrl = "https://www.youtube.com/@eng-fadyshehata";
    public const string XUrl = "https://x.com/FadyShehataEg";
    public const string TikTokUrl = "https://www.tiktok.com/@fady.shehata0";
    public const string FiverrUrl = "https://www.fiverr.com/fadyshehata_eg";
    public const string AcademyUrl = "https://alroadtec.com/fady.php";
    public const string DeveloperGitHubUrl = "https://github.com/" + GitHubOwner;

    private static string GetAssemblyVersion()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            var buildMetadata = informational.IndexOf('+');
            return buildMetadata > 0 ? informational[..buildMetadata] : informational;
        }

        var assemblyVersion = assembly.GetName().Version;
        return assemblyVersion is null
            ? "0.0.0"
            : assemblyVersion.Revision > 0
                ? assemblyVersion.ToString()
                : assemblyVersion.ToString(3);
    }
}
