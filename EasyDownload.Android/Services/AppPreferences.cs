using Android.Content;

namespace EasyDownload.Mobile.Services;

public static class AppPreferences
{
    private const string PreferencesName = "easy_download";
    private const string LanguageKey = "language";

    public static string GetLanguage(Context context) =>
        context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!
            .GetString(LanguageKey, "ar") ?? "ar";

    public static void SetLanguage(Context context, string language)
    {
        var editor = context.GetSharedPreferences(PreferencesName, FileCreationMode.Private)!.Edit()!;
        editor.PutString(LanguageKey, language);
        editor.Apply();
    }
}
