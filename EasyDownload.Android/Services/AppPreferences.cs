using Android.Content;

namespace EasyDownload.Mobile.Services;

public static class AppPreferences
{
    private const string PreferencesName = "easy_download";
    private const string LanguageKey = "language";
    private const string FormatKey = "default_format";
    private const string DownloadFolderKey = "download_folder";
    private const string ThemeKey = "theme";
    private const string LargeTextKey = "large_text";
    private const string VisualDescriptionsKey = "visual_descriptions";

    public static string GetLanguage(Context context) =>
        context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!
            .GetString(LanguageKey, "ar") ?? "ar";

    public static void SetLanguage(Context context, string language)
    {
        var editor = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!.Edit()!;
        editor.PutString(LanguageKey, language);
        editor.Apply();
    }

    public static string GetFormat(Context context) => GetString(context, FormatKey, "best");
    public static void SetFormat(Context context, string value) => PutString(context, FormatKey, value);

    public static string GetDownloadFolder(Context context) =>
        SanitizeFolder(GetString(context, DownloadFolderKey, "EasyDownload"));

    public static void SetDownloadFolder(Context context, string value) =>
        PutString(context, DownloadFolderKey, SanitizeFolder(value));

    public static string GetTheme(Context context) => GetString(context, ThemeKey, "system");
    public static void SetTheme(Context context, string value) => PutString(context, ThemeKey, value);

    public static bool GetLargeText(Context context) => GetBool(context, LargeTextKey, false);
    public static void SetLargeText(Context context, bool value) => PutBool(context, LargeTextKey, value);

    public static bool GetVisualDescriptions(Context context) =>
        GetBool(context, VisualDescriptionsKey, true);

    public static void SetVisualDescriptions(Context context, bool value) =>
        PutBool(context, VisualDescriptionsKey, value);

    private static string SanitizeFolder(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(value.Select(character => invalid.Contains(character) ? '_' : character).ToArray())
            .Trim(' ', '/', '\\', '.');
        return string.IsNullOrWhiteSpace(safe) ? "EasyDownload" : safe[..Math.Min(safe.Length, 60)];
    }

    private static string GetString(Context context, string key, string fallback) =>
        context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!
            .GetString(key, fallback) ?? fallback;

    private static void PutString(Context context, string key, string value)
    {
        var editor = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!.Edit()!;
        editor.PutString(key, value);
        editor.Apply();
    }

    private static bool GetBool(Context context, string key, bool fallback) =>
        context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!
            .GetBoolean(key, fallback);

    private static void PutBool(Context context, string key, bool value)
    {
        var editor = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!.Edit()!;
        editor.PutBoolean(key, value);
        editor.Apply();
    }
}
