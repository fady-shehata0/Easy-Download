using EasyDownload.Services;
using Xunit;

namespace EasyDownload.Tests;

public class SoundServiceTests
{
    [Fact]
    public void DefaultSettings_EnableEveryEventWithAPreset()
    {
        var settings = SoundService.CreateDefaultSettings();

        Assert.True(settings.Enabled);
        Assert.Equal(75, settings.Volume);
        Assert.Equal(SoundService.AllEvents.Count, settings.Events.Count);
        foreach (var ev in SoundService.AllEvents)
        {
            var cfg = settings.GetOrCreate(ev);
            Assert.True(cfg.Enabled);
            Assert.NotEqual(SoundService.NoneId, cfg.SoundId);
            Assert.Contains(SoundService.Presets, p => p.Id == cfg.SoundId);
        }
    }

    [Fact]
    public void Normalize_ClampsVolumeAndFillsMissingEvents()
    {
        var raw = new SoundSettings
        {
            Enabled = false,
            Volume = 250,
            Events = new()
            {
                [nameof(AppSoundEvent.AppOpen)] = new SoundEventConfig { Enabled = false, SoundId = "startup_crystal", CustomPath = "a.wav" }
            }
        };

        var normalized = SoundService.Normalize(raw);

        Assert.False(normalized.Enabled);
        Assert.Equal(100, normalized.Volume);
        var open = normalized.GetOrCreate(AppSoundEvent.AppOpen);
        Assert.False(open.Enabled);
        Assert.Equal("startup_crystal", open.SoundId);
        Assert.Equal("a.wav", open.CustomPath);
        var close = normalized.GetOrCreate(AppSoundEvent.AppClose);
        Assert.True(close.Enabled);
        Assert.Equal("shutdown_calm", close.SoundId);
    }

    [Fact]
    public void Normalize_NullResetsToDefaults()
    {
        var normalized = SoundService.Normalize(null);

        Assert.True(normalized.Enabled);
        Assert.Equal(75, normalized.Volume);
        Assert.Equal(SoundService.AllEvents.Count, normalized.Events.Count);
    }

    [Fact]
    public void Clone_IsIndependentOfOriginal()
    {
        var original = SoundService.CreateDefaultSettings();
        var copy = original.Clone();

        copy.Volume = 10;
        copy.Enabled = false;
        copy.GetOrCreate(AppSoundEvent.LinkCopied).SoundId = SoundService.CustomId;

        Assert.Equal(75, original.Volume);
        Assert.True(original.Enabled);
        Assert.Equal("copy_ping", original.GetOrCreate(AppSoundEvent.LinkCopied).SoundId);
    }

    [Fact]
    public void ScalePcm16Wav_AtFullVolumeReturnsSameBytes()
    {
        var wav = BuildWav([1000, -1000, short.MaxValue, short.MinValue]);

        var scaled = SoundService.ScalePcm16Wav(wav, 100);

        Assert.Same(wav, scaled);
    }

    [Fact]
    public void ScalePcm16Wav_HalvesSamplesAndClampsVolume()
    {
        var wav = BuildWav([1000, -1000, 20000, -20000]);

        var scaled = SoundService.ScalePcm16Wav(wav, 50);

        Assert.Equal((short)500, BitConverter.ToInt16(scaled, 44));
        Assert.Equal((short)-500, BitConverter.ToInt16(scaled, 46));
        Assert.Equal((short)10000, BitConverter.ToInt16(scaled, 48));
        Assert.Equal((short)-10000, BitConverter.ToInt16(scaled, 50));
        var clampedHigh = SoundService.ScalePcm16Wav(wav, 500);
        Assert.Same(wav, clampedHigh);
        var muted = SoundService.ScalePcm16Wav(wav, 0);
        Assert.Equal((short)0, BitConverter.ToInt16(muted, 44));
    }

    [Fact]
    public void ScalePcm16Wav_LeavesNonWavDataUntouched()
    {
        var garbage = new byte[64];
        garbage[0] = (byte)'N';

        var result = SoundService.ScalePcm16Wav(garbage, 25);

        Assert.Same(garbage, result);
    }

    private static byte[] BuildWav(short[] samples)
    {
        const int sampleRate = 44100;
        const short channels = 1;
        const short bitsPerSample = 16;
        int dataBytes = samples.Length * 2;
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8.ToArray());
        w.Write(36 + dataBytes);
        w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray());
        w.Write(16);
        w.Write((short)1);
        w.Write(channels);
        w.Write(sampleRate);
        w.Write(sampleRate * channels * bitsPerSample / 8);
        w.Write((short)(channels * bitsPerSample / 8));
        w.Write(bitsPerSample);
        w.Write("data"u8.ToArray());
        w.Write(dataBytes);
        foreach (var sample in samples) w.Write(sample);
        w.Flush();
        return ms.ToArray();
    }
}
