using System.IO;
using System.Text;

namespace EasyDownload.Services;

/// <summary>Writes small configuration files atomically and keeps a .bak copy for recovery.</summary>
public static class AtomicFile
{
    public static void WriteAllText(string path, string content, Encoding? encoding = null)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        encoding ??= new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        try
        {
            File.WriteAllText(temp, content, encoding);
            if (File.Exists(path))
            {
                var backup = path + ".bak";
                try
                {
                    File.Replace(temp, path, backup, ignoreMetadataErrors: true);
                }
                catch (IOException)
                {
                    File.Copy(path, backup, overwrite: true);
                    File.Move(temp, path, overwrite: true);
                }
            }
            else
            {
                File.Move(temp, path, overwrite: true);
            }
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }

    /// <summary>Reads the main file, recovering from its .bak copy when the main file is missing or corrupt.</summary>
    public static string? ReadAllTextWithBackup(string path, out Exception? error)
    {
        error = null;
        if (File.Exists(path))
        {
            try { return File.ReadAllText(path); }
            catch (Exception ex) { error = ex; }
        }
        var backup = path + ".bak";
        if (File.Exists(backup))
        {
            try { return File.ReadAllText(backup); }
            catch (Exception ex) { error ??= ex; }
        }
        return null;
    }
}
