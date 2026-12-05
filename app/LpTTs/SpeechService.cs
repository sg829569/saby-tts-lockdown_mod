using System.Collections.Concurrent;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace LpTTs;

/// <summary>
/// Owns the speech queue. Synthesis and playback happen on one background
/// thread so utterances never overlap and Stop can interrupt the current one.
/// </summary>
public sealed class SpeechService : IDisposable
{
    private readonly BlockingCollection<SpeakRequest> _queue = new(new ConcurrentQueue<SpeakRequest>());
    private readonly Thread _worker;
    private readonly IGameAudioSink _sink;
    private readonly object _gate = new();
    private readonly List<PcmOutput> _active = new();
    private volatile bool _disposed;

    public bool IsSpeaking { get; private set; }
    public int QueuedCount => _queue.Count;
    public string LastSpoken { get; private set; } = string.Empty;
    public string LastVoice { get; private set; } = string.Empty;
    public string LastError { get; private set; } = string.Empty;

    public SpeechService(IGameAudioSink sink)
    {
        _sink = sink;
        _worker = new Thread(WorkerLoop)
        {
            IsBackground = true,
            Name = "lp-tts speech worker",
        };
        _worker.SetApartmentState(ApartmentState.STA);
        _worker.Start();
    }

    public void Enqueue(SpeakRequest request)
    {
        if (_disposed || _queue.IsAddingCompleted)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return;
        }

        _queue.Add(request);
    }

    public void Stop()
    {
        while (_queue.TryTake(out _))
        {
            // Drop anything that has not started yet.
        }

        lock (_gate)
        {
            foreach (var output in _active)
            {
                try { output.Output.Stop(); } catch { }
            }
        }
    }

    private void WorkerLoop()
    {
        foreach (var request in _queue.GetConsumingEnumerable())
        {
            IsSpeaking = true;
            try
            {
                var pcm = TtsEngine.SynthesizePcm(
                    request.Text,
                    request.Voice,
                    request.Rate,
                    request.Volume);

                LastSpoken = request.Text;
                LastVoice = TtsEngine.ResolveVoice(request.Voice) ?? request.Voice ?? string.Empty;
                LastError = string.Empty;

                if (request.SendToGame)
                {
                    _sink.Send(pcm, TtsEngine.SampleRate);
                }

                if (request.PlayLocally)
                {
                    PlayPcm(pcm, request.OutputDeviceId, request.MonitorLocally);
                }
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
            }
            finally
            {
                IsSpeaking = false;
            }
        }
    }

    /// <summary>
    /// Plays PCM to a specific endpoint (null/empty = system default). When
    /// <paramref name="monitorOnDefault"/> is set and a specific endpoint is
    /// used, the same audio is also played on the default speakers so the user
    /// can hear what the game hears.
    /// </summary>
    private void PlayPcm(byte[] pcm, string? deviceId, bool monitorOnDefault)
    {
        var outputs = new List<PcmOutput>();
        using var finished = new CountdownEvent(1);

        try
        {
            outputs.Add(CreateOutput(pcm, deviceId));

            if (monitorOnDefault && !string.IsNullOrWhiteSpace(deviceId))
            {
                outputs.Add(CreateOutput(pcm, string.Empty));
            }

            lock (_gate)
            {
                _active.AddRange(outputs);
            }

            finished.Reset(outputs.Count);
            foreach (var output in outputs)
            {
                output.Output.PlaybackStopped += (_, _) =>
                {
                    try { finished.Signal(); } catch { }
                };
            }

            foreach (var output in outputs)
            {
                output.Output.Play();
            }

            var seconds = pcm.Length / (double)(TtsEngine.SampleRate * 2);
            finished.Wait(TimeSpan.FromSeconds(Math.Max(5, seconds + 10)));
        }
        catch (Exception ex)
        {
            LastError = "Audio output failed: " + ex.Message;
        }
        finally
        {
            lock (_gate)
            {
                foreach (var output in outputs)
                {
                    _active.Remove(output);
                }
            }

            foreach (var output in outputs)
            {
                output.Dispose();
            }
        }
    }

    private static PcmOutput CreateOutput(byte[] pcm, string? deviceId)
    {
        var parts = new List<IDisposable>();

        try
        {
            MMDevice? device = null;

            if (!string.IsNullOrWhiteSpace(deviceId))
            {
                device = AudioRoute.TryGetDevice(deviceId);
            }

            device ??= AudioRoute.GetDefaultRenderDevice();
            parts.Add(device);

            var stream = new MemoryStream(pcm);
            parts.Add(stream);

            var raw = new RawSourceWaveStream(
                stream,
                new WaveFormat(TtsEngine.SampleRate, TtsEngine.BitsPerSample, TtsEngine.Channels));
            parts.Add(raw);

            // WASAPI shared mode needs the endpoint's mix format (usually
            // 48 kHz float stereo); MediaFoundation resamples and upmixes.
            var resampler = new MediaFoundationResampler(raw, device.AudioClient.MixFormat)
            {
                ResamplerQuality = 60,
            };
            parts.Add(resampler);

            var output = new WasapiOut(device, AudioClientShareMode.Shared, false, 100);
            parts.Add(output);
            output.Init(resampler);

            return new PcmOutput(output, parts);
        }
        catch
        {
            foreach (var part in parts)
            {
                try { part.Dispose(); } catch { }
            }

            throw;
        }
    }

    private sealed class PcmOutput : IDisposable
    {
        private readonly List<IDisposable> _parts;

        public PcmOutput(WasapiOut output, List<IDisposable> parts)
        {
            Output = output;
            _parts = parts;
        }

        public WasapiOut Output { get; }

        public void Dispose()
        {
            foreach (var part in _parts)
            {
                try { part.Dispose(); } catch { }
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _queue.CompleteAdding();
        Stop();
        try { _worker.Join(TimeSpan.FromSeconds(2)); } catch { }
        _queue.Dispose();
    }

    /// <summary>Play rendered PCM once, blocking until it finishes (CLI + tests).</summary>
    public static void PlayOnce(byte[] pcm, string? deviceId = null)
    {
        PlayPcmTo(pcm, deviceId);
    }

    /// <summary>Playback helper that does not need a service instance.</summary>
    public static void PlayPcmTo(byte[] pcm, string? deviceId)
    {
        using var output = CreateOutput(pcm, deviceId);
        using var finished = new ManualResetEventSlim(false);
        output.Output.PlaybackStopped += (_, _) => finished.Set();
        output.Output.Play();
        var seconds = pcm.Length / (double)(TtsEngine.SampleRate * 2);
        finished.Wait(TimeSpan.FromSeconds(Math.Max(5, seconds + 10)));
    }
}
