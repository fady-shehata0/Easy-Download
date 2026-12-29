using System.Security.Cryptography;
using System.Text;

namespace EasyDownload.Services;

public static class ClipboardPolicy
{
    public const int MaximumHashes = 50;

    public static string Hash(string value)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    public static List<string> Normalize(IEnumerable<string> values)
    {
        var hashes = new List<string>();
        foreach (var value in values.Where(static value => !string.IsNullOrWhiteSpace(value)))
        {
            var normalized = value.Length == 64 && value.All(Uri.IsHexDigit) ? value.ToUpperInvariant() : Hash(value);
            hashes.Remove(normalized);
            hashes.Add(normalized);
        }
        return hashes.TakeLast(MaximumHashes).ToList();
    }
}
