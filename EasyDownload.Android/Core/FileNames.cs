using System.Text;

namespace EasyDownload.Mobile.Core;

public static class FileNames
{
    // Linux and FUSE limit a name to 255 bytes; leave room for " (1)" and temporary suffixes.
    public const int MaxBytes = 200;
    private const string Invalid = "\\/:*?\"<>|";

    public static string Sanitize(string name)
    {
        var cleaned = new string(name.Select(c => Invalid.Contains(c) || char.IsControl(c) ? '_' : c).ToArray())
            .Trim(' ', '.');
        if (cleaned.Length == 0) return "download";

        var extension = Path.GetExtension(cleaned);
        if (Encoding.UTF8.GetByteCount(extension) > 20) extension = "";
        var budget = MaxBytes - Encoding.UTF8.GetByteCount(extension);
        var stem = new StringBuilder();
        foreach (var rune in cleaned[..^extension.Length].EnumerateRunes())
        {
            budget -= rune.Utf8SequenceLength;
            if (budget < 0) break;
            stem.Append(rune.ToString());
        }
        return stem + extension;
    }
}
