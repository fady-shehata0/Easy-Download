using System.IO;
using System.Media;
using System.Windows;

namespace EasyDownload.Services;

public enum AppSoundEvent
{
    AppOpen,
    AppClose,
    LinkCopied,
    LinkPasted,
    LinkVerified,
    DownloadStarted,
    DownloadCompleted,
    DownloadFailed
}

public sealed record SoundPreset(string Id, string LocKey, string FileName);

public sealed class SoundEventConfig
{
    public bool Enabled { get; set; } = true;
    public string SoundId { get; set; } = "none";
    public string CustomPath { get; set; } = "";
}

public sealed class SoundSettings
{
    public bool Enabled { get; set; } = true;
    public int Volume { get; set; } = 75;
    public Dictionary<string, SoundEventConfig> Events { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public SoundEventConfig GetOrCreate(AppSoundEvent ev)
    {
        var key = ev.ToString();
        if (!Events.TryGetValue(key, out var cfg) || cfg == null)
        {
            cfg = SoundService.CreateDefaultEventConfig(ev);
            Events[key] = cfg;
        }
        return cfg;
    }

    public SoundSettings Clone()
    {
        var copy = new SoundSettings
        {
            Enabled = Enabled,
            Volume = Math.Clamp(Volume, 0, 100)
        };
        foreach (var ev in SoundService.AllEvents)
        {
            var src = GetOrCreate(ev);
            copy.Events[ev.ToString()] = new SoundEventConfig
            {
                Enabled = src.Enabled,
                SoundId = src.SoundId,
                CustomPath = src.CustomPath
            };
        }
        return copy;
    }
}

/// <summary>Plays embedded expressive event sounds (or user-selected WAV files) with in-memory volume scaling.</summary>
public sealed class SoundService
{
    public const string NoneId = "none";
    public const string CustomId = "custom";

    public static IReadOnlyList<AppSoundEvent> AllEvents { get; } =
    [
        AppSoundEvent.AppOpen,
        AppSoundEvent.AppClose,
        AppSoundEvent.LinkCopied,
        AppSoundEvent.LinkPasted,
        AppSoundEvent.LinkVerified,
        AppSoundEvent.DownloadStarted,
        AppSoundEvent.DownloadCompleted,
        AppSoundEvent.DownloadFailed
    ];

    public static IReadOnlyList<SoundPreset> Presets { get; } =
    [
        new("startup_warm", "SoundPresetStartupWarm", "startup_warm.wav"),
        new("startup_crystal", "SoundPresetStartupCrystal", "startup_crystal.wav"),
        new("shutdown_calm", "SoundPresetShutdownCalm", "shutdown_calm.wav"),
        new("shutdown_soft", "SoundPresetShutdownSoft", "shutdown_soft.wav"),
        new("copy_ping", "SoundPresetCopyPing", "copy_ping.wav"),
        new("copy_spark", "SoundPresetCopySpark", "copy_spark.wav"),
        new("paste_tick", "SoundPresetPasteTick", "paste_tick.wav"),
        new("paste_click", "SoundPresetPasteClick", "paste_click.wav"),
        new("verify_ding", "SoundPresetVerifyDing", "verify_ding.wav"),
        new("download_start", "SoundPresetDownloadStart", "download_start.wav"),
        new("complete_chord", "SoundPresetCompleteChord", "complete_chord.wav"),
        new("complete_fanfare", "SoundPresetCompleteFanfare", "complete_fanfare.wav"),
        new("error_soft", "SoundPresetErrorSoft", "error_soft.wav"),
        new("error_alert", "SoundPresetErrorAlert", "error_alert.wav")
    ];

    // Declared after AllEvents/Presets so the singleton's default settings can use them safely.
    public static SoundService Instance { get; } = new();

    private readonly object _lock = new();
    private readonly Dictionary<string, byte[]> _resourceCache = new(StringComparer.OrdinalIgnoreCase);
    private SoundSettings _settings = CreateDefaultSettings();
    private Task _playbackChain = Task.CompletedTask;
    private int _pendingSounds;
    private const int MaxQueuedSounds = 3;

    public SoundSettings Settings
    {
        get { lock (_lock) return _settings.Clone(); }
        set
        {
            lock (_lock)
            {
                _settings = Normalize(value);
            }
        }
    }

    public static SoundEventConfig CreateDefaultEventConfig(AppSoundEvent ev) => ev switch
    {
        AppSoundEvent.AppOpen => new SoundEventConfig { Enabled = true, SoundId = "startup_warm" },
        AppSoundEvent.AppClose => new SoundEventConfig { Enabled = true, SoundId = "shutdown_calm" },
        AppSoundEvent.LinkCopied => new SoundEventConfig { Enabled = true, SoundId = "copy_ping" },
        AppSoundEvent.LinkPasted => new SoundEventConfig { Enabled = true, SoundId = "paste_tick" },
        AppSoundEvent.LinkVerified => new SoundEventConfig { Enabled = true, SoundId = "verify_ding" },
        AppSoundEvent.DownloadStarted => new SoundEventConfig { Enabled = true, SoundId = "download_start" },
        AppSoundEvent.DownloadCompleted => new SoundEventConfig { Enabled = true, SoundId = "complete_chord" },
        AppSoundEvent.DownloadFailed => new SoundEventConfig { Enabled = true, SoundId = "error_soft" },
        _ => new SoundEventConfig { Enabled = false, SoundId = NoneId }
    };

    public static SoundSettings CreateDefaultSettings()
    {
        var settings = new SoundSettings { Enabled = true, Volume = 75 };
        foreach (var ev in AllEvents)
            settings.Events[ev.ToString()] = CreateDefaultEventConfig(ev);
        return settings;
    }

    public static SoundSettings Normalize(SoundSettings? raw)
    {
        var result = CreateDefaultSettings();
        if (raw == null) return result;
        result.Enabled = raw.Enabled;
        result.Volume = Math.Clamp(raw.Volume, 0, 100);
        if (raw.Events != null)
        {
            foreach (var ev in AllEvents)
            {
                var key = ev.ToString();
                SoundEventConfig? cfg = null;
                if (raw.Events.TryGetValue(key, out var direct) && direct != null)
                {
                    cfg = direct;
                }
                else
                {
                    foreach (var entry in raw.Events)
                    {
                        if (entry.Value != null && string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase))
                        {
                            cfg = entry.Value;
                            break;
                        }
                    }
                }
                if (cfg == null) continue;
                var validId = string.IsNullOrWhiteSpace(cfg.SoundId) ? NoneId : cfg.SoundId;
                if (validId != NoneId && validId != CustomId &&
                    !Presets.Any(p => string.Equals(p.Id, validId, StringComparison.OrdinalIgnoreCase)))
                {
                    validId = NoneId;
                }
                result.Events[key] = new SoundEventConfig
                {
                    Enabled = cfg.Enabled,
                    SoundId = validId,
                    CustomPath = cfg.CustomPath ?? ""
                };
            }
        }
        return result;
    }

    public static string GetEventLocalizationKey(AppSoundEvent ev) => ev switch
    {
        AppSoundEvent.AppOpen => "SoundEventAppOpen",
        AppSoundEvent.AppClose => "SoundEventAppClose",
        AppSoundEvent.LinkCopied => "SoundEventLinkCopied",
        AppSoundEvent.LinkPasted => "SoundEventLinkPasted",
        AppSoundEvent.LinkVerified => "SoundEventLinkVerified",
        AppSoundEvent.DownloadStarted => "SoundEventDownloadStarted",
        AppSoundEvent.DownloadCompleted => "SoundEventDownloadCompleted",
        AppSoundEvent.DownloadFailed => "SoundEventDownloadFailed",
        _ => "SoundEventAppOpen"
    };

    public void Play(AppSoundEvent ev, bool wait = false)
    {
        bool enabled;
        int volume;
        string soundId;
        string customPath;
        lock (_lock)
        {
            enabled = _settings.Enabled;
            volume = _settings.Volume;
            var cfg = _settings.GetOrCreate(ev);
            if (!cfg.Enabled) return;
            soundId = cfg.SoundId;
            customPath = cfg.CustomPath;
        }
        if (!enabled || volume <= 0 || soundId == NoneId) return;
        PlayInternal(soundId, customPath, volume, wait);
    }

    public void Preview(string soundId, string customPath = "", int? volumeOverride = null)
    {
        int volume;
        lock (_lock) volume = Math.Clamp(volumeOverride ?? _settings.Volume, 0, 100);
        if (volume <= 0 || string.IsNullOrWhiteSpace(soundId) || soundId == NoneId) return;
        PlayInternal(soundId, customPath, volume, wait: false);
    }

    private void PlayInternal(string soundId, string customPath, int volume, bool wait)
    {
        void Run()
        {
            try
            {
                var raw = LoadWavBytes(soundId, customPath);
                if (raw == null || raw.Length == 0) return;
                var scaled = volume >= 100 ? raw : ScalePcm16Wav(raw, volume);
                using var ms = new MemoryStream(scaled, writable: false);
                using var player = new SoundPlayer(ms);
                player.PlaySync();
            }
            catch
            {
                // Audio failures must never disrupt downloads or crash the UI.
            }
        }

        // Play one sound at a time so event sounds never overlap into noise. Waiting callers are
        // queued too (never run PlaySync on the WPF UI thread, which would freeze the window).
        lock (_lock)
        {
            if (!wait && _pendingSounds >= MaxQueuedSounds) return;
            _pendingSounds++;
            _playbackChain = _playbackChain.ContinueWith(_ =>
            {
                try { Run(); }
                finally
                {
                    lock (_lock) _pendingSounds--;
                }
            }, TaskScheduler.Default);
        }
    }

    private byte[]? LoadWavBytes(string soundId, string customPath)
    {
        if (soundId == CustomId)
        {
            if (string.IsNullOrWhiteSpace(customPath) || !File.Exists(customPath)) return null;
            return File.ReadAllBytes(customPath);
        }

        var preset = Presets.FirstOrDefault(p => string.Equals(p.Id, soundId, StringComparison.OrdinalIgnoreCase));
        if (preset == null) return null;

        lock (_lock)
        {
            if (_resourceCache.TryGetValue(preset.Id, out var cached))
                return cached;
        }

        var uri = new Uri($"pack://application:,,,/EasyDownload;component/Assets/Sounds/{preset.FileName}", UriKind.Absolute);
        var streamInfo = Application.GetResourceStream(uri);
        if (streamInfo == null) return null;
        using var stream = streamInfo.Stream;
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        var bytes = ms.ToArray();
        lock (_lock) _resourceCache[preset.Id] = bytes;
        return bytes;
    }

    /// <summary>Scales a standard 16-bit PCM WAV byte array to the requested volume (0-100).</summary>
    public static byte[] ScalePcm16Wav(byte[] wavBytes, int volumePercent)
    {
        if (wavBytes.Length < 44) return wavBytes;
        var factor = Math.Clamp(volumePercent, 0, 100) / 100.0;
        if (factor >= 0.999) return wavBytes;

        // Verify RIFF/WAVE header and find PCM fmt + data chunks.
        if (wavBytes[0] != 'R' || wavBytes[1] != 'I' || wavBytes[2] != 'F' || wavBytes[3] != 'F' ||
            wavBytes[8] != 'W' || wavBytes[9] != 'A' || wavBytes[10] != 'V' || wavBytes[11] != 'E')
            return wavBytes;

        short audioFormat = 0;
        short bitsPerSample = 0;
        int dataOffset = -1;
        int dataLength = 0;

        int pos = 12;
        while (pos + 8 <= wavBytes.Length)
        {
            var chunkId0 = wavBytes[pos];
            var chunkId1 = wavBytes[pos + 1];
            var chunkId2 = wavBytes[pos + 2];
            var chunkId3 = wavBytes[pos + 3];
            int chunkSize = BitConverter.ToInt32(wavBytes, pos + 4);
            if (chunkSize < 0) break;
            int chunkDataStart = pos + 8;

            if (chunkId0 == 'f' && chunkId1 == 'm' && chunkId2 == 't' && chunkId3 == ' ' && chunkSize >= 16 && chunkDataStart + 16 <= wavBytes.Length)
            {
                audioFormat = BitConverter.ToInt16(wavBytes, chunkDataStart);
                bitsPerSample = BitConverter.ToInt16(wavBytes, chunkDataStart + 14);
            }
            else if (chunkId0 == 'd' && chunkId1 == 'a' && chunkId2 == 't' && chunkId3 == 'a')
            {
                dataOffset = chunkDataStart;
                dataLength = Math.Min(chunkSize, wavBytes.Length - chunkDataStart);
                break;
            }

            pos = chunkDataStart + chunkSize + (chunkSize & 1);
        }

        if (audioFormat != 1 || bitsPerSample != 16 || dataOffset < 0 || dataLength <= 0)
            return wavBytes;

        var copy = (byte[])wavBytes.Clone();
        int end = dataOffset + dataLength - 1;
        for (int i = dataOffset; i < end; i += 2)
        {
            short sample = BitConverter.ToInt16(copy, i);
            int scaled = (int)Math.Round(sample * factor);
            scaled = Math.Clamp(scaled, short.MinValue, short.MaxValue);
            copy[i] = (byte)(scaled & 0xFF);
            copy[i + 1] = (byte)((scaled >> 8) & 0xFF);
        }
        return copy;
    }
}
