using NAudio.Wave;
using Windows.Foundation;
using Windows.Media.SpeechSynthesis;
using Windows.Storage.Streams;

namespace LpTTs;

/// <summary>
/// Windows.Media (OneCore) speech synthesis.
///
/// The desktop SAPI engine only exposes the old "Desktop" voices. The newer
/// OneCore voices - including Microsoft Katja - are only reachable through
/// Windows.Media.SpeechSynthesis, so this engine handles those and converts
/// the returned WAV to the app's 48 kHz mono 16-bit PCM.
/// </summary>
public static class WinRtTts
{
    public static IReadOnlyList<string> GetVoices()
    {
        try
        {
            return SpeechSynthesizer.AllVoices
                .Select(v => v.DisplayName)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    public static string? Resolve(string? requested)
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

            var partial = voices.FirstOrDefault(v => v.Contains(requested, StringComparison.OrdinalIgnoreCase));
            if (partial is not null)
            {
                return partial;
            }
        }

        return null;
    }

    /// <summary>Synthesize to raw 48 kHz mono 16-bit PCM.</summary>
    public static byte[] SynthesizePcm(string text, string? voiceName, int rate, int volume)
    {
        var wav = SynthesizeWav(text, voiceName, rate, volume);
        return ToPcm48k(wav);
    }

    private static byte[] SynthesizeWav(string text, string? voiceName, int rate, int volume)
    {
        using var synth = new SpeechSynthesizer();

        if (!string.IsNullOrWhiteSpace(voiceName))
        {
            var match = SpeechSynthesizer.AllVoices.FirstOrDefault(
                v => string.Equals(v.DisplayName, voiceName, StringComparison.OrdinalIgnoreCase))
                ?? SpeechSynthesizer.AllVoices.FirstOrDefault(
                    v => v.DisplayName.Contains(voiceName, StringComparison.OrdinalIgnoreCase));

            if (match is not null)
            {
                synth.Voice = match;
            }
        }

        // OneCore speaking rate is a multiplier (0.5 - 6.0); map SAPI's
        // -10..10 onto it around 1.0.
        synth.Options.SpeakingRate = Math.Clamp(Math.Pow(2.0, Math.Clamp(rate, -10, 10) / 10.0), 0.5, 6.0);

        // AudioVolume is a 0.0 - 1.0 fraction here (unlike SAPI's 0 - 100).
        synth.Options.AudioVolume = Math.Clamp(volume, 0, 100) / 100.0;

        var operation = synth.SynthesizeTextToStreamAsync(text);
        var stream = Await(operation);

        try
        {
            ulong size = stream.Size;
            if (size == 0 || size > 64 * 1024 * 1024)
            {
                throw new InvalidOperationException("Speech synthesis returned no audio.");
            }

            var input = stream.GetInputStreamAt(0);
            using var reader = new DataReader(input)
            {
                InputStreamOptions = InputStreamOptions.Partial,
            };

            Await(reader.LoadAsync((uint)size));

            var bytes = new byte[size];
            reader.ReadBytes(bytes);
            return bytes;
        }
        finally
        {
            stream.Dispose();
        }
    }

    private static byte[] ToPcm48k(byte[] wav)
    {
        using var source = new MemoryStream(wav);
        using var reader = new WaveFileReader(source);

        var target = new WaveFormat(TtsEngine.SampleRate, TtsEngine.BitsPerSample, TtsEngine.Channels);
        using var resampler = new MediaFoundationResampler(reader, target)
        {
            ResamplerQuality = 60,
        };

        using var output = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;

        while ((read = resampler.Read(buffer, 0, buffer.Length)) > 0)
        {
            output.Write(buffer, 0, read);
        }

        return output.ToArray();
    }

    /// <summary>
    /// Waits for a WinRT async operation without needing the AsTask()
    /// extension, so this works with plain CsWinRT projections.
    /// </summary>
    private static T Await<T>(IAsyncOperation<T> operation)
    {
        while (operation.Status == AsyncStatus.Started)
        {
            Thread.Sleep(5);
        }

        if (operation.Status != AsyncStatus.Completed)
        {
            throw new InvalidOperationException(
                $"Speech operation ended with {operation.Status}: {operation.ErrorCode?.Message}");
        }

        return operation.GetResults();
    }
}
