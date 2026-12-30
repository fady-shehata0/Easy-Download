using Android.Content;
using Android.OS;
using Android.Provider;
using Environment = Android.OS.Environment;

namespace EasyDownload.Mobile.Services;

public sealed record StoredFile(string Uri, string MimeType);

public sealed class AndroidFileStore(Context context)
{
    public async Task<StoredFile> PublishAsync(string sourcePath, string displayName, string mimeType, CancellationToken ct)
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Q)
            return await PublishWithMediaStoreAsync(sourcePath, displayName, mimeType, ct).ConfigureAwait(false);

        var folder = Path.Combine(
            Environment.GetExternalStoragePublicDirectory(Environment.DirectoryDownloads)!.AbsolutePath,
            "EasyDownload");
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, EnsureUniqueName(folder, displayName));
        await using var input = File.OpenRead(sourcePath);
        await using var output = File.Create(target);
        await input.CopyToAsync(output, ct).ConfigureAwait(false);
        var publicUri = global::Android.Net.Uri.FromFile(new Java.IO.File(target))
            ?? throw new IOException("Android could not open the saved file.");
        return new StoredFile(
            publicUri.ToString() ?? throw new IOException("Android could not represent the saved file URI."),
            mimeType);
    }

    private async Task<StoredFile> PublishWithMediaStoreAsync(
        string sourcePath,
        string displayName,
        string mimeType,
        CancellationToken ct)
    {
        var values = new ContentValues();
        values.Put(MediaStore.IMediaColumns.DisplayName, displayName);
        values.Put(MediaStore.IMediaColumns.MimeType, mimeType);
        values.Put(MediaStore.IMediaColumns.RelativePath, Environment.DirectoryDownloads + "/EasyDownload");
        values.Put(MediaStore.IMediaColumns.IsPending, 1);

        var resolver = context.ContentResolver!;
        var uri = resolver.Insert(MediaStore.Downloads.ExternalContentUri, values)
            ?? throw new IOException("Android could not create the download.");
        try
        {
            await using var input = File.OpenRead(sourcePath);
            await using var output = resolver.OpenOutputStream(uri)!;
            await input.CopyToAsync(output, ct).ConfigureAwait(false);

            values.Clear();
            values.Put(MediaStore.IMediaColumns.IsPending, 0);
            resolver.Update(uri, values, null, null);
            return new StoredFile(
                uri.ToString() ?? throw new IOException("Android could not represent the saved file URI."),
                mimeType);
        }
        catch
        {
            resolver.Delete(uri, null, null);
            throw;
        }
    }

    private static string EnsureUniqueName(string folder, string name)
    {
        var path = Path.Combine(folder, name);
        if (!File.Exists(path)) return name;
        var stem = Path.GetFileNameWithoutExtension(name);
        var extension = Path.GetExtension(name);
        var index = 1;
        string candidate;
        do candidate = Path.Combine(folder, $"{stem} ({index++}){extension}");
        while (File.Exists(candidate));
        return Path.GetFileName(candidate);
    }
}
