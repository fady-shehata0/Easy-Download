using Android.Content;
using Android.OS;
using EasyDownload.Mobile.Core;

namespace EasyDownload.Mobile.Services;

public sealed class AppUpdateService
{
    public async Task<AppUpdateInfo?> CheckAsync(Context context, CancellationToken ct)
    {
        using var noRedirect = CreateClient(context, followRedirects: false);
        using var api = CreateClient(context, followRedirects: true);
        return await new ReleaseChecker(noRedirect, api).CheckAsync(
            AppVersion.Code(context),
            ReleaseVersion.Abi(Build.SupportedAbis?.FirstOrDefault()),
            message => global::Android.Util.Log.Info("EasyDownload", message),
            ct).ConfigureAwait(false);
    }

    private static HttpClient CreateClient(Context context, bool followRedirects)
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = followRedirects })
        {
            Timeout = TimeSpan.FromSeconds(20)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"EasyDownload/{AppVersion.Name(context)}");
        return client;
    }
}
