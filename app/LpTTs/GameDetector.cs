using System.Diagnostics;

namespace LpTTs;

/// <summary>
/// Watches for the Lockdown Protocol process with a cheap two-second poll.
/// Raises <see cref="Changed"/> only on the running/stopped edges.
/// </summary>
public sealed class GameDetector : IDisposable
{
    private static readonly string[] Names =
    {
        "LockdownProtocol-Win64-Shipping",
        "LockdownProtocol",
    };

    private readonly System.Threading.Timer _timer;
    private readonly Action<bool>? _changed;
    private int _running;
    private bool _disposed;

    public GameDetector(Action<bool>? changed = null)
    {
        _changed = changed;

        // -1 means "not checked yet", so the first poll always reports the
        // current state. That hides the window when the app is started while
        // the game is already running.
        _running = -1;

        // First check shortly after startup, then every two seconds.
        _timer = new System.Threading.Timer(_ => Poll(), null, 1500, 2000);
    }

    public bool IsRunning => Volatile.Read(ref _running) == 1;

    private void Poll()
    {
        if (_disposed)
        {
            return;
        }

        bool running;
        try
        {
            running = Detect();
        }
        catch
        {
            return;
        }

        int next = running ? 1 : 0;
        int previous = Interlocked.Exchange(ref _running, next);
        if (previous == next)
        {
            return;
        }

        try
        {
            _changed?.Invoke(running);
        }
        catch
        {
            // A listener must never stop detection.
        }
    }

    private static bool Detect()
    {
        foreach (var name in Names)
        {
            var matches = Process.GetProcessesByName(name);
            if (matches.Length == 0)
            {
                continue;
            }

            foreach (var process in matches)
            {
                process.Dispose();
            }

            return true;
        }

        return false;
    }

    public void Dispose()
    {
        _disposed = true;
        _timer.Dispose();
    }
}
