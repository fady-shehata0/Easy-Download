namespace EasyDownload.Mobile.Core;

public static class ReleaseVersion
{
    public static bool TryParse(string? version, out int code)
    {
        code = 0;
        var parts = (version ?? "").Trim().TrimStart('v').Split('-', '+')[0].Split('.');
        if (parts.Length is < 2 or > 3 ||
            !int.TryParse(parts[0], out var major) ||
            !int.TryParse(parts[1], out var minor) ||
            !int.TryParse(parts.Length == 3 ? parts[2] : "0", out var patch) ||
            major is < 0 or > 2000 || minor is < 0 or > 999 || patch is < 0 or > 999)
            return false;
        code = (major * 1_000_000) + (minor * 1_000) + patch;
        return true;
    }

    /// <summary>Reads the tag from the redirect target of github.com/{repo}/releases/latest.</summary>
    public static string? TagFromLocation(Uri? location)
    {
        if (location is null) return null;
        const string marker = "/releases/tag/";
        var path = location.IsAbsoluteUri ? location.AbsolutePath : location.OriginalString;
        var index = path.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0) return null;
        var tag = Uri.UnescapeDataString(path[(index + marker.Length)..]).Trim('/');
        return tag.Length == 0 ? null : tag;
    }

    public static string Abi(string? deviceAbi) =>
        deviceAbi?.Contains("x86", StringComparison.OrdinalIgnoreCase) == true ? "x86_64" : "arm64-v8a";

    public static string ApkName(string version, string abi) => $"EasyDownload-Android-{version}-{abi}.apk";
}
