using System.Speech.AudioFormat;
using System.Speech.Synthesis;

namespace LpTTs;

/// <summary>
/// Thin wrapper around Windows SAPI. Every call produces 48 kHz, 16-bit,
/// mono PCM, which is the format the game's voice path works with.
/// </summary>
public static class TtsEngine
{
    public const int SampleRate = 48000;
    public const short Channels = 1;
    public const short BitsPerSample = 16;

    /// <summary>Voice used when the user has not picked one.</summary>
    public const string PreferredVoice = "Microsoft Katja";

    /// <summary>
    /// All voices the app can speak with: OneCore voices (Windows.Media) first,
    /// then any desktop-only SAPI voices. Deduplicated by base name so the list
    /// does not show "David" and "David Desktop" as separate entries.
    /// </summary>
    public static IReadOnlyList<string> GetVoices()
    {
        var windows = WinRtTts.GetVoices();
        var sapi = GetSapiVoices();

        if (windows.Count == 0)
        {
            return sapi;
        }

        var result = new List<string>(windows);
        var seen = new HashSet<string>(windows.Select(VoiceKey), StringComparer.OrdinalIgnoreCase);

        foreach (var voice in sapi)
        {
            if (seen.Add(VoiceKey(voice)))
            {
                result.Add(voice);
            }
        }

        return result;
    }

    public static IReadOnlyList<string> GetSapiVoices()
    {
        try
        {
            using var synth = new SpeechSynthesizer();
            return synth.GetInstalledVoices()
                .Where(v => v.Enabled)
                .Select(v => v.VoiceInfo.Name ?? string.Empty)
                .Where(n => n.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    /// <summary>
    /// Picks the voice to use: the requested one if installed, otherwise
    /// Microsoft Katja, otherwise the first installed voice.
    /// </summary>
    public static string? ResolveVoice(string? requested)
    {
        var voices = GetVoices();
        if (voices.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(requested))
        {
            var exact = voices.FirstOrDefault(v => string.Equals(v, requested, StringComparison.OrdinalIgnoreCase));
            if (exact is not null)
            {
                return exact;
            }

            // Accept legacy names such as "Microsoft David Desktop" and the
            // base name "Microsoft David" interchangeably.
            var key = VoiceKey(requested);
            var normalized = voices.FirstOrDefault(
                v => string.Equals(VoiceKey(v), key, StringComparison.OrdinalIgnoreCase));
            if (normalized is not null)
            {
                return normalized;
            }

            var partial = voices.FirstOrDefault(v => v.Contains(requested, StringComparison.OrdinalIgnoreCase));
            if (partial is not null)
            {
                return partial;
            }
        }

        return voices.FirstOrDefault(v => v.Contains(PreferredVoice, StringComparison.OrdinalIgnoreCase))
            ?? voices[0];
    }

    /// <summary>Synthesize text to raw PCM (no WAV header).</summary>
    public static byte[] SynthesizePcm(string text, string? voice, int rate, int volume)
    {
        var resolved = ResolveVoice(voice);

        if (resolved is not null && WinRtTts.Resolve(resolved) is not null)
        {
            return WinRtTts.SynthesizePcm(text, resolved, rate, volume);
        }

        return SynthesizeSapiPcm(text, resolved ?? voice, rate, volume);
    }

    private static byte[] SynthesizeSapiPcm(string text, string? voice, int rate, int volume)
    {
        using var synth = new SpeechSynthesizer();
        synth.Rate = Math.Clamp(rate, -10, 10);
        synth.Volume = Math.Clamp(volume, 0, 100);

        if (!string.IsNullOrWhiteSpace(voice))
        {
            try
            {
                synth.SelectVoice(voice);
            }
            catch
            {
                // Unknown voice (uninstalled since the setting was saved) - use default.
            }
        }

        using var pcm = new MemoryStream();
        var format = new SpeechAudioFormatInfo(SampleRate, AudioBitsPerSample.Sixteen, AudioChannel.Mono);
        synth.SetOutputToAudioStream(pcm, format);
        synth.Speak(text);
        return pcm.ToArray();
    }

    private static string VoiceKey(string name)
    {
        var trimmed = name.Replace(" Desktop", string.Empty, StringComparison.OrdinalIgnoreCase);
        int dash = trimmed.IndexOf(" - ", StringComparison.Ordinal);
        if (dash > 0)
        {
            trimmed = trimmed[..dash];
        }

        return trimmed.Trim();
    }

    /// <summary>Wrap raw PCM in a minimal RIFF/WAVE header.</summary>
    public static byte[] PcmToWav(byte[] pcm, int sampleRate = SampleRate, short channels = Channels, short bits = BitsPerSample)
    {
        int blockAlign = channels * bits / 8;
        int byteRate = sampleRate * blockAlign;
        int dataLength = pcm.Length;

        using var outStream = new MemoryStream(44 + dataLength);
        using var w = new BinaryWriter(outStream);

        w.Write("RIFF"u8.ToArray());
        w.Write(36 + dataLength);
        w.Write("WAVE"u8.ToArray());

        w.Write("fmt "u8.ToArray());
        w.Write(16);              // PCM chunk size
        w.Write((short)1);        // PCM
        w.Write(channels);
        w.Write(sampleRate);
        w.Write(byteRate);
        w.Write((short)blockAlign);
        w.Write(bits);

        w.Write("data"u8.ToArray());
        w.Write(dataLength);
        w.Write(pcm);
        w.Flush();

        return outStream.ToArray();
    }

    public static void SaveWav(string path, byte[] pcm)
    {
        var full = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllBytes(full, PcmToWav(pcm));
    }
}
