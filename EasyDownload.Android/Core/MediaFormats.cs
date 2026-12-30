namespace EasyDownload.Mobile.Core;

public static class MediaFormats
{
    /// <summary>The yt-dlp -f expression for a quality key; unknown keys mean best MP4 video.</summary>
    public static string Selector(string format) => format switch
    {
        "1080" => "bv*[height<=1080][ext=mp4]+ba[ext=m4a]/b[height<=1080]/b",
        "720" => "bv*[height<=720][ext=mp4]+ba[ext=m4a]/b[height<=720]/b",
        "480" => "bv*[height<=480][ext=mp4]+ba[ext=m4a]/b[height<=480]/b",
        "360" => "bv*[height<=360][ext=mp4]+ba[ext=m4a]/b[height<=360]/b",
        "mp3" or "m4a" or "wav" => "ba/b",
        "audio" => "ba[ext=m4a]/ba/b",
        _ => "bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/bv*+ba/b"
    };

    /// <summary>Keys that need FFmpeg to convert the audio to that container.</summary>
    public static bool ConvertsAudio(string format) => format is "mp3" or "m4a" or "wav";
}
