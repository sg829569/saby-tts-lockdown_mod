using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace LpTTs;

/// <summary>A playback (render) or recording (capture) endpoint.</summary>
public sealed record AudioEndpoint(string Id, string Name, bool IsDefault, bool IsDefaultComms);

/// <summary>
/// Chooses where synthesized speech comes out.
///
/// Voice changers (Voicemod, Clownfish, VB-Cable, Steam Remote Play) install a
/// virtual *microphone* plus a matching virtual *playback* endpoint. Audio
/// rendered into that playback endpoint is presented on the virtual
/// microphone, so playing TTS there is indistinguishable from speaking into
/// the mic for any app that records the virtual mic.
///
/// No driver is installed by this project: the route only uses an endpoint the
/// user already has.
/// </summary>
public static class AudioRoute
{
    private static readonly string[] VoiceChangerHints =
    {
        "voicemod",
        "clownfish",
        "cable input",
        "vb-audio",
        "dummy output",
        "virtual",
        "steam streaming speakers",
    };

    public static IReadOnlyList<AudioEndpoint> RenderEndpoints() => Enumerate(DataFlow.Render);

    public static IReadOnlyList<AudioEndpoint> CaptureEndpoints() => Enumerate(DataFlow.Capture);

    /// <summary>True if the name looks like a virtual playback endpoint that feeds a virtual mic.</summary>
    public static bool IsVirtualFeeder(string name) => VirtualRank(name) < int.MaxValue;

    /// <summary>The preferred virtual playback endpoint, or null when none is installed.</summary>
    public static AudioEndpoint? FindBestFeeder()
    {
        AudioEndpoint? best = null;
        int bestRank = int.MaxValue;

        foreach (var endpoint in RenderEndpoints())
        {
            int rank = VirtualRank(endpoint.Name);
            if (rank < bestRank)
            {
                bestRank = rank;
                best = endpoint;
            }
        }

        return best;
    }

    /// <summary>The virtual microphone that a feeder endpoint drives, if it can be identified.</summary>
    public static AudioEndpoint? FindVirtualMic(string feederName)
    {
        var needle = CaptureNeedle(feederName);
        if (needle is null)
        {
            return null;
        }

        foreach (var endpoint in CaptureEndpoints())
        {
            if (endpoint.Name.Contains(needle, StringComparison.OrdinalIgnoreCase))
            {
                return endpoint;
            }
        }

        return null;
    }

    /// <summary>
    /// Turns a saved setting into a concrete endpoint id:
    ///   null  -> the best virtual feeder, or "" (speakers) when none exists
    ///   ""    -> "" (system default speakers)
    ///   other -> itself, or the best feeder if that endpoint disappeared
    /// </summary>
    public static string ResolveOutputId(string? configuredId)
    {
        if (configuredId is null)
        {
            return FindBestFeeder()?.Id ?? string.Empty;
        }

        if (configuredId.Length == 0)
        {
            return string.Empty;
        }

        return EndpointExists(configuredId) ? configuredId : FindBestFeeder()?.Id ?? string.Empty;
    }

    /// <summary>True when a saved endpoint id still refers to an active device.</summary>
    public static bool EndpointExists(string id)
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDevice(id);
            return device.State == DeviceState.Active;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Resolves a saved endpoint id; null when it no longer exists.</summary>
    public static MMDevice? TryGetDevice(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            return enumerator.GetDevice(id);
        }
        catch
        {
            return null;
        }
    }

    public static MMDevice GetDefaultRenderDevice()
    {
        using var enumerator = new MMDeviceEnumerator();
        return enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
    }

    /// <summary>Finds a render endpoint by exact id or by a (partial) friendly name.</summary>
    public static AudioEndpoint? FindRender(string idOrName)
    {
        var endpoints = RenderEndpoints();
        var exact = endpoints.FirstOrDefault(e => string.Equals(e.Id, idOrName, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact;
        }

        return endpoints
            .Where(e => e.Name.Contains(idOrName, StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.Name.Length)
            .FirstOrDefault();
    }

    public static string DescribeDevices()
    {
        var sb = new System.Text.StringBuilder();

        sb.AppendLine("Playback (render) endpoints:");
        foreach (var endpoint in RenderEndpoints())
        {
            sb.Append("  ")
              .Append(endpoint.IsDefault ? "[default] " : endpoint.IsDefaultComms ? "[comms]   " : "          ")
              .Append(endpoint.Name)
              .Append(IsVirtualFeeder(endpoint.Name) ? "   [virtual-mic feeder]" : string.Empty)
              .AppendLine();
        }

        sb.AppendLine();
        sb.AppendLine("Recording (capture) endpoints:");
        foreach (var endpoint in CaptureEndpoints())
        {
            sb.Append("  ")
              .Append(endpoint.IsDefault ? "[default] " : endpoint.IsDefaultComms ? "[comms]   " : "          ")
              .Append(endpoint.Name)
              .AppendLine();
        }

        return sb.ToString();
    }

    /// <summary>
    /// Plays a short tone into the best virtual feeder and records the matching
    /// virtual microphone, returning a human-readable report. Proves the route
    /// end-to-end without launching a game.
    /// </summary>
    public static string SelfTest()
    {
        var feeder = FindBestFeeder();
        if (feeder is null)
        {
            return "No virtual playback endpoint found (Voicemod, Clownfish, VB-Cable or similar).";
        }

        var mic = FindVirtualMic(feeder.Name);
        if (mic is null)
        {
            return $"Found feeder '{feeder.Name}' but no matching virtual microphone was detected.";
        }

        using var micDevice = TryGetDevice(mic.Id);
        if (micDevice is null)
        {
            return $"Virtual microphone '{mic.Name}' could not be opened.";
        }

        float peak = 0f;

        void OnData(object? sender, WaveInEventArgs e)
        {
            var value = Peak(e.Buffer.AsSpan(0, e.BytesRecorded), ((WasapiCapture)sender!).WaveFormat);
            if (value > peak)
            {
                peak = value;
            }
        }

        using var capture = new WasapiCapture(micDevice);
        capture.DataAvailable += OnData;
        capture.StartRecording();
        Thread.Sleep(300);

        var tone = Tone(TimeSpan.FromSeconds(1.2), 440.0, 0.35f);
        SpeechService.PlayPcmTo(tone, feeder.Id);

        Thread.Sleep(400);
        capture.StopRecording();

        var percent = peak * 100.0;
        var verdict = peak > 0.01f ? "PASS" : "FAIL";

        return string.Join(Environment.NewLine,
            $"Feeder : {feeder.Name}",
            $"Mic    : {mic.Name}",
            $"Peak   : {percent:F1}% of full scale",
            $"Result : {verdict} - {(verdict == "PASS" ? "audio written to the feeder reached the virtual mic." : "nothing was recorded; the feeder may be exclusive to its own app.")}");
    }

    /// <summary>48 kHz mono 16-bit sine tone, matching the speech format.</summary>
    public static byte[] Tone(TimeSpan duration, double hertz, float amplitude)
    {
        int samples = (int)(TtsEngine.SampleRate * duration.TotalSeconds);
        var data = new byte[samples * 2];

        for (int i = 0; i < samples; i++)
        {
            double value = Math.Sin(2 * Math.PI * hertz * i / TtsEngine.SampleRate) * amplitude;
            short sample = (short)Math.Clamp(value * short.MaxValue, short.MinValue, short.MaxValue);
            data[i * 2] = (byte)(sample & 0xFF);
            data[(i * 2) + 1] = (byte)((sample >> 8) & 0xFF);
        }

        return data;
    }

    private static float Peak(ReadOnlySpan<byte> data, WaveFormat format)
    {
        float peak = 0f;

        if (format.Encoding == WaveFormatEncoding.IeeeFloat && format.BitsPerSample == 32)
        {
            for (int i = 0; i + 4 <= data.Length; i += 4)
            {
                float value = Math.Abs(BitConverter.ToSingle(data.Slice(i, 4)));
                if (value > peak)
                {
                    peak = value;
                }
            }
        }
        else if (format.BitsPerSample == 16)
        {
            for (int i = 0; i + 2 <= data.Length; i += 2)
            {
                float value = Math.Abs(BitConverter.ToInt16(data.Slice(i, 2)) / 32768f);
                if (value > peak)
                {
                    peak = value;
                }
            }
        }
        else if (format.BitsPerSample == 32)
        {
            for (int i = 0; i + 4 <= data.Length; i += 4)
            {
                float value = Math.Abs(BitConverter.ToInt32(data.Slice(i, 4)) / 2147483648f);
                if (value > peak)
                {
                    peak = value;
                }
            }
        }

        return peak;
    }

    private static IReadOnlyList<AudioEndpoint> Enumerate(DataFlow flow)
    {
        var list = new List<AudioEndpoint>();

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            string? defaultId = null;
            string? commsId = null;

            try
            {
                using var device = enumerator.GetDefaultAudioEndpoint(flow, Role.Multimedia);
                defaultId = device.ID;
            }
            catch
            {
                // No default endpoint of this kind.
            }

            try
            {
                using var device = enumerator.GetDefaultAudioEndpoint(flow, Role.Communications);
                commsId = device.ID;
            }
            catch
            {
                // No communications endpoint.
            }

            foreach (var device in enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active))
            {
                try
                {
                    bool isDefault = string.Equals(device.ID, defaultId, StringComparison.Ordinal);
                    bool isComms = string.Equals(device.ID, commsId, StringComparison.Ordinal);
                    list.Add(new AudioEndpoint(device.ID, device.FriendlyName, isDefault, isComms));
                }
                finally
                {
                    device.Dispose();
                }
            }
        }
        catch
        {
            // Audio endpoints are best-effort.
        }

        return list;
    }

    private static int VirtualRank(string name)
    {
        if (name.Contains("voicemod", StringComparison.OrdinalIgnoreCase)) return 0;
        if (name.Contains("clownfish", StringComparison.OrdinalIgnoreCase)) return 1;
        if (name.Contains("cable input", StringComparison.OrdinalIgnoreCase)) return 2;
        if (name.Contains("vb-audio", StringComparison.OrdinalIgnoreCase)) return 3;
        if (name.Contains("dummy output", StringComparison.OrdinalIgnoreCase)) return 4;
        if (name.Contains("virtual", StringComparison.OrdinalIgnoreCase)) return 5;
        if (name.Contains("steam streaming speakers", StringComparison.OrdinalIgnoreCase)) return 6;
        return int.MaxValue;
    }

    private static string? CaptureNeedle(string feederName)
    {
        if (feederName.Contains("voicemod", StringComparison.OrdinalIgnoreCase)) return "voicemod";
        if (feederName.Contains("clownfish", StringComparison.OrdinalIgnoreCase)) return "clownfish";
        if (feederName.Contains("cable input", StringComparison.OrdinalIgnoreCase)) return "cable output";
        if (feederName.Contains("vb-audio", StringComparison.OrdinalIgnoreCase)) return "cable output";
        if (feederName.Contains("dummy output", StringComparison.OrdinalIgnoreCase)) return "voicemod";
        if (feederName.Contains("steam streaming speakers", StringComparison.OrdinalIgnoreCase)) return "steam streaming microphone";
        return null;
    }
}
