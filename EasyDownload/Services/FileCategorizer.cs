namespace EasyDownload.Services;

/// <summary>Logical file categories used for automatic folder organization and UI display.</summary>
public enum FileCategory
{
    Video,
    Audio,
    Image,
    Archive,
    Document,
    Program,
    Other
}

/// <summary>Classifies files by extension, MIME type, or media format and resolves category subfolders.</summary>
public static class FileCategorizer
{
    private static readonly Dictionary<string, FileCategory> ExtensionMap = new(StringComparer.OrdinalIgnoreCase)
    {
        // Video
        [".mp4"] = FileCategory.Video,
        [".mkv"] = FileCategory.Video,
        [".webm"] = FileCategory.Video,
        [".mov"] = FileCategory.Video,
        [".avi"] = FileCategory.Video,
        [".flv"] = FileCategory.Video,
        [".wmv"] = FileCategory.Video,
        [".m4v"] = FileCategory.Video,
        [".3gp"] = FileCategory.Video,
        [".ts"] = FileCategory.Video,
        [".mts"] = FileCategory.Video,
        [".m2ts"] = FileCategory.Video,
        [".mpg"] = FileCategory.Video,
        [".mpeg"] = FileCategory.Video,
        [".ogv"] = FileCategory.Video,
        [".vob"] = FileCategory.Video,
        [".asf"] = FileCategory.Video,

        // Audio
        [".mp3"] = FileCategory.Audio,
        [".m4a"] = FileCategory.Audio,
        [".wav"] = FileCategory.Audio,
        [".flac"] = FileCategory.Audio,
        [".ogg"] = FileCategory.Audio,
        [".opus"] = FileCategory.Audio,
        [".aac"] = FileCategory.Audio,
        [".wma"] = FileCategory.Audio,
        [".aiff"] = FileCategory.Audio,
        [".alac"] = FileCategory.Audio,
        [".amr"] = FileCategory.Audio,
        [".mid"] = FileCategory.Audio,
        [".midi"] = FileCategory.Audio,
        [".ape"] = FileCategory.Audio,

        // Images
        [".jpg"] = FileCategory.Image,
        [".jpeg"] = FileCategory.Image,
        [".png"] = FileCategory.Image,
        [".gif"] = FileCategory.Image,
        [".bmp"] = FileCategory.Image,
        [".webp"] = FileCategory.Image,
        [".svg"] = FileCategory.Image,
        [".ico"] = FileCategory.Image,
        [".tiff"] = FileCategory.Image,
        [".tif"] = FileCategory.Image,
        [".heic"] = FileCategory.Image,
        [".heif"] = FileCategory.Image,
        [".avif"] = FileCategory.Image,
        [".raw"] = FileCategory.Image,
        [".psd"] = FileCategory.Image,
        [".ai"] = FileCategory.Image,
        [".cr2"] = FileCategory.Image,
        [".nef"] = FileCategory.Image,

        // Archives / Compressed files
        [".zip"] = FileCategory.Archive,
        [".rar"] = FileCategory.Archive,
        [".7z"] = FileCategory.Archive,
        [".tar"] = FileCategory.Archive,
        [".gz"] = FileCategory.Archive,
        [".tgz"] = FileCategory.Archive,
        [".bz2"] = FileCategory.Archive,
        [".xz"] = FileCategory.Archive,
        [".iso"] = FileCategory.Archive,
        [".dmg"] = FileCategory.Archive,
        [".cab"] = FileCategory.Archive,
        [".wim"] = FileCategory.Archive,
        [".zst"] = FileCategory.Archive,
        [".lz"] = FileCategory.Archive,
        [".lzma"] = FileCategory.Archive,
        [".ace"] = FileCategory.Archive,
        [".arj"] = FileCategory.Archive,

        // Documents
        [".pdf"] = FileCategory.Document,
        [".doc"] = FileCategory.Document,
        [".docx"] = FileCategory.Document,
        [".xls"] = FileCategory.Document,
        [".xlsx"] = FileCategory.Document,
        [".ppt"] = FileCategory.Document,
        [".pptx"] = FileCategory.Document,
        [".odt"] = FileCategory.Document,
        [".ods"] = FileCategory.Document,
        [".odp"] = FileCategory.Document,
        [".rtf"] = FileCategory.Document,
        [".txt"] = FileCategory.Document,
        [".csv"] = FileCategory.Document,
        [".json"] = FileCategory.Document,
        [".xml"] = FileCategory.Document,
        [".md"] = FileCategory.Document,
        [".epub"] = FileCategory.Document,
        [".mobi"] = FileCategory.Document,
        [".azw3"] = FileCategory.Document,
        [".djvu"] = FileCategory.Document,
        [".xps"] = FileCategory.Document,
        [".tex"] = FileCategory.Document,
        [".log"] = FileCategory.Document,
        [".yaml"] = FileCategory.Document,
        [".yml"] = FileCategory.Document,

        // Programs / Installers / Packages
        [".exe"] = FileCategory.Program,
        [".msi"] = FileCategory.Program,
        [".msix"] = FileCategory.Program,
        [".appx"] = FileCategory.Program,
        [".appxbundle"] = FileCategory.Program,
        [".apk"] = FileCategory.Program,
        [".xapk"] = FileCategory.Program,
        [".aab"] = FileCategory.Program,
        [".bat"] = FileCategory.Program,
        [".cmd"] = FileCategory.Program,
        [".ps1"] = FileCategory.Program,
        [".sh"] = FileCategory.Program,
        [".deb"] = FileCategory.Program,
        [".rpm"] = FileCategory.Program,
        [".pkg"] = FileCategory.Program,
        [".appimage"] = FileCategory.Program,
        [".jar"] = FileCategory.Program,
        [".dll"] = FileCategory.Program,
        [".sys"] = FileCategory.Program,
        [".bin"] = FileCategory.Program,
        [".img"] = FileCategory.Program
    };

    public static IReadOnlyList<FileCategory> AllCategories { get; } =
    [
        FileCategory.Video,
        FileCategory.Audio,
        FileCategory.Image,
        FileCategory.Archive,
        FileCategory.Document,
        FileCategory.Program,
        FileCategory.Other
    ];

    public static bool IsKnownDirectExtension(string? fileNameOrPath)
    {
        if (string.IsNullOrWhiteSpace(fileNameOrPath)) return false;
        var ext = System.IO.Path.GetExtension(fileNameOrPath);
        return !string.IsNullOrWhiteSpace(ext) && ExtensionMap.ContainsKey(ext);
    }

    public static bool IsKnownDirectExtension(Uri uri)
        => IsKnownDirectExtension(uri.AbsolutePath);

    /// <summary>Determines the file category from file name / extension and optional MIME type.</summary>
    public static FileCategory Categorize(string? fileName, string? mimeType = null)
    {
        if (!string.IsNullOrWhiteSpace(fileName))
        {
            var lower = fileName.Trim().ToLowerInvariant();
            if (lower.EndsWith(".tar.gz", StringComparison.Ordinal) ||
                lower.EndsWith(".tar.bz2", StringComparison.Ordinal) ||
                lower.EndsWith(".tar.xz", StringComparison.Ordinal))
                return FileCategory.Archive;

            var ext = System.IO.Path.GetExtension(lower);
            if (!string.IsNullOrWhiteSpace(ext) && ExtensionMap.TryGetValue(ext, out var byExt))
                return byExt;
        }

        if (!string.IsNullOrWhiteSpace(mimeType))
            return CategorizeByMime(mimeType);

        return FileCategory.Other;
    }

    public static FileCategory CategorizeByMime(string? mimeType)
    {
        if (string.IsNullOrWhiteSpace(mimeType)) return FileCategory.Other;
        var value = mimeType.Split(';')[0].Trim().ToLowerInvariant();

        if (value.StartsWith("video/", StringComparison.Ordinal)) return FileCategory.Video;
        if (value.StartsWith("audio/", StringComparison.Ordinal)) return FileCategory.Audio;
        if (value.StartsWith("image/", StringComparison.Ordinal)) return FileCategory.Image;

        if (value is "application/zip" or "application/x-zip-compressed" or "application/x-rar-compressed" or
            "application/vnd.rar" or "application/x-7z-compressed" or "application/gzip" or "application/x-gzip" or
            "application/x-tar" or "application/x-bzip2" or "application/x-xz" or "application/x-iso9660-image" or
            "application/x-apple-diskimage" or "application/zstd" or "application/x-compress" or "application/x-compressed")
            return FileCategory.Archive;

        if (value is "application/x-msdownload" or "application/x-msi" or "application/x-msdos-program" or
            "application/vnd.microsoft.portable-executable" or "application/vnd.android.package-archive" or
            "application/x-debian-package" or "application/x-rpm" or "application/java-archive" or
            "application/x-executable" or "application/x-sh")
            return FileCategory.Program;

        if (value is "application/pdf" or "application/msword" or "application/rtf" or "application/json" or
            "application/xml" or "application/epub+zip" or "application/vnd.ms-excel" or
            "application/vnd.ms-powerpoint" or "application/x-yaml" ||
            value.StartsWith("application/vnd.openxmlformats-officedocument.", StringComparison.Ordinal) ||
            value.StartsWith("application/vnd.oasis.opendocument.", StringComparison.Ordinal) ||
            (value.StartsWith("text/", StringComparison.Ordinal) && value != "text/html"))
            return FileCategory.Document;

        return FileCategory.Other;
    }

    public static FileCategory CategoryFromMediaFormat(string? formatKey)
        => formatKey is "mp3" or "m4a" or "wav" or "audio"
            ? FileCategory.Audio
            : FileCategory.Video;

    public static string GetFolderName(FileCategory category, AppLanguage language)
        => language == AppLanguage.Arabic
            ? category switch
            {
                FileCategory.Video => "فيديو",
                FileCategory.Audio => "صوتيات",
                FileCategory.Image => "صور",
                FileCategory.Archive => "ملفات مضغوطة",
                FileCategory.Document => "مستندات",
                FileCategory.Program => "برامج",
                _ => "أخرى"
            }
            : category switch
            {
                FileCategory.Video => "Videos",
                FileCategory.Audio => "Audio",
                FileCategory.Image => "Images",
                FileCategory.Archive => "Archives",
                FileCategory.Document => "Documents",
                FileCategory.Program => "Programs",
                _ => "Other"
            };

    public static string GetLocalizationKey(FileCategory category) => category switch
    {
        FileCategory.Video => "CategoryVideo",
        FileCategory.Audio => "CategoryAudio",
        FileCategory.Image => "CategoryImage",
        FileCategory.Archive => "CategoryArchive",
        FileCategory.Document => "CategoryDocument",
        FileCategory.Program => "CategoryProgram",
        _ => "CategoryOther"
    };

    public static string GetIcon(FileCategory category) => category switch
    {
        FileCategory.Video => "🎬",
        FileCategory.Audio => "🎵",
        FileCategory.Image => "🖼️",
        FileCategory.Archive => "📦",
        FileCategory.Document => "📄",
        FileCategory.Program => "⚙️",
        _ => "📁"
    };

    /// <summary>Computes the target directory for a category without creating it on disk.</summary>
    public static string ResolveTargetFolder(string baseFolder, FileCategory category, AppLanguage language, bool autoOrganize)
    {
        if (string.IsNullOrWhiteSpace(baseFolder))
            baseFolder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (!autoOrganize) return baseFolder;
        return System.IO.Path.Combine(baseFolder, GetFolderName(category, language));
    }

    /// <summary>Creates the target category folder if needed and returns its full path.</summary>
    public static string EnsureTargetFolder(string baseFolder, FileCategory category, AppLanguage language, bool autoOrganize, out bool createdNow)
    {
        var folder = ResolveTargetFolder(baseFolder, category, language, autoOrganize);
        createdNow = !System.IO.Directory.Exists(folder);
        System.IO.Directory.CreateDirectory(folder);
        return folder;
    }
}
