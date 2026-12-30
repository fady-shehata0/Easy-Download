using Android.Content;
using Android.Content.PM;
using Android.OS;

namespace EasyDownload.Mobile.Services;

public static class AppVersion
{
    public static string Name(Context context) =>
        PackageInfo(context).VersionName ?? "0.0.0";

    public static long Code(Context context)
    {
        var package = PackageInfo(context);
        return Build.VERSION.SdkInt >= BuildVersionCodes.P
            ? package.LongVersionCode
            : package.VersionCode;
    }

    public static int FromName(string version)
    {
        var core = version.Trim().TrimStart('v').Split('-', '+')[0];
        var parts = core.Split('.');
        if (parts.Length is < 2 or > 3 ||
            !int.TryParse(parts[0], out var major) ||
            !int.TryParse(parts[1], out var minor) ||
            !int.TryParse(parts.Length == 3 ? parts[2] : "0", out var patch))
            throw new FormatException($"Invalid version '{version}'.");
        return checked((major * 1_000_000) + (minor * 1_000) + patch);
    }

    private static PackageInfo PackageInfo(Context context)
    {
        var manager = context.PackageManager
            ?? throw new InvalidOperationException("PackageManager is unavailable.");
        var packageName = context.PackageName
            ?? throw new InvalidOperationException("Package name is unavailable.");
        var package = Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu
            ? manager.GetPackageInfo(packageName, (PackageInfoFlags)0)
            : manager.GetPackageInfo(packageName, 0);
        return package ?? throw new InvalidOperationException("Application package information is unavailable.");
    }
}
