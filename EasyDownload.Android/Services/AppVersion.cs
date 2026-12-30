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
