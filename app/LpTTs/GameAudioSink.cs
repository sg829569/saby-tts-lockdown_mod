using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;

namespace LpTTs;

/// <summary>
/// Destination for synthesized PCM inside the game process.
/// The native hook (not built yet) will connect to <see cref="NamedPipeAudioSink"/>.
/// </summary>
public interface IGameAudioSink : IDisposable
{
    bool IsConnected { get; }
    void Send(byte[] pcm, int sampleRate);
}

/// <summary>Used while the in-process hook is not installed.</summary>
public sealed class NullGameAudioSink : IGameAudioSink
{
    public bool IsConnected => false;
    public void Send(byte[] pcm, int sampleRate) { }
    public void Dispose() { }
}

/// <summary>
/// Named-pipe server for the in-process hook.
///
/// Wire format (little endian):
///   handshake: ASCII "LPTTS1\n"
///   frame:     int32 sampleRate, int32 byteCount, byteCount bytes of s16le mono PCM
///
/// The hook is expected to buffer PCM and feed it to the game's voice path in
/// 20 ms frames (960 samples at 48 kHz).
/// </summary>
public sealed class NamedPipeAudioSink : IGameAudioSink
{
    public const string PipeName = "lp-tts-audio";

    private readonly CancellationTokenSource _cts = new();
    private readonly object _gate = new();
    private NamedPipeServerStream? _pipe;
    private volatile bool _connected;
    private readonly Task _acceptTask;

    public bool IsConnected => _connected;

    public NamedPipeAudioSink()
    {
        _acceptTask = Task.Run(AcceptLoopAsync);
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = new NamedPipeServerStream(
                    PipeName,
                    PipeDirection.Out,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await pipe.WaitForConnectionAsync(_cts.Token).ConfigureAwait(false);

                var hello = Encoding.ASCII.GetBytes("LPTTS1\n");
                await pipe.WriteAsync(hello, _cts.Token).ConfigureAwait(false);
                await pipe.FlushAsync(_cts.Token).ConfigureAwait(false);

                lock (_gate)
                {
                    _pipe = pipe;
                    _connected = true;
                }

                // A write-only pipe only learns about a disconnect on the next
                // write, so poll the cheap IsConnected flag while we wait.
                while (!_cts.IsCancellationRequested && pipe.IsConnected)
                {
                    await Task.Delay(250, _cts.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // shutting down
            }
            catch
            {
                // Broken pipe / client went away. Recreate on the next loop.
            }
            finally
            {
                lock (_gate)
                {
                    if (ReferenceEquals(_pipe, pipe))
                    {
                        _pipe = null;
                        _connected = false;
                    }
                }

                try { pipe?.Dispose(); } catch { }
            }

            try
            {
                await Task.Delay(500, _cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    public void Send(byte[] pcm, int sampleRate)
    {
        if (pcm.Length == 0)
        {
            return;
        }

        lock (_gate)
        {
            var pipe = _pipe;
            if (pipe is null || !pipe.IsConnected)
            {
                return;
            }

            try
            {
                Span<byte> header = stackalloc byte[8];
                BinaryPrimitives.WriteInt32LittleEndian(header, sampleRate);
                BinaryPrimitives.WriteInt32LittleEndian(header[4..], pcm.Length);
                pipe.Write(header);
                pipe.Write(pcm);
                pipe.Flush();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[lp-tts] pipe write failed: {ex.Message}");
                try { pipe.Dispose(); } catch { }
                _pipe = null;
                _connected = false;
            }
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        lock (_gate)
        {
            try { _pipe?.Dispose(); } catch { }
            _pipe = null;
            _connected = false;
        }

        try { _acceptTask.Wait(TimeSpan.FromSeconds(2)); } catch { }
        _cts.Dispose();
    }
}
