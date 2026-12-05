namespace LpTTs;

/// <summary>
/// Process-wide state shared by the standalone window and the overlay panel.
///
/// There is exactly one speech queue, one command watcher and one audio sink,
/// so the two front-ends can be used together without duplicating work.
/// </summary>
public sealed class TtsController : IDisposable
{
    private readonly object _sync = new();
    private readonly NamedPipeAudioSink _sink;
    private readonly SpeechService _service;
    private readonly CommandWatcher _watcher;
    private readonly GameDetector _game;
    private readonly System.Threading.Timer _statusTimer;
    private string? _routeCache;
    private DateTime _routeCacheUtc;
    private DateTime _lastTrimUtc;
    private bool _disposed;

    public TtsController()
    {
        Settings = AppSettings.Load();
        _sink = new NamedPipeAudioSink();
        _service = new SpeechService(_sink);
        _watcher = new CommandWatcher();
        _game = new GameDetector(running =>
        {
            try { GameChanged?.Invoke(running); } catch { }
        });

        _watcher.SpeakRequested += text => _service.Enqueue(Snapshot(text));
        _watcher.StopRequested += () => _service.Stop();
        _watcher.ToggleRequested += () => RequestOverlayToggle();

        // Status must keep updating even when both windows are hidden (the
        // mod treats a stale status file as "app not running").
        _statusTimer = new System.Threading.Timer(_ => Maintain(), null, 800, 1000);
    }

    /// <summary>Raised when the game starts (true) or exits (false).</summary>
    public event Action<bool>? GameChanged;

    /// <summary>Raised when something (game F8, tray menu, hotkey) wants the overlay toggled.</summary>
    public event Action? OverlayToggleRequested;

    public AppSettings Settings { get; }

    /// <summary>Lock guarding <see cref="Settings"/> reads/writes from the UI thread.</summary>
    public object SyncRoot => _sync;

    public SpeechService Service => _service;
    public CommandWatcher Watcher => _watcher;
    public NamedPipeAudioSink Sink => _sink;
    public bool IsGameRunning => _game.IsRunning;

    public SpeakRequest Snapshot(string text)
    {
        lock (_sync)
        {
            return new SpeakRequest(
                text,
                Settings.Voice,
                Settings.Rate,
                Settings.Volume,
                Settings.PlayLocally,
                Settings.SendToGame,
                AudioRoute.ResolveOutputId(Settings.OutputDeviceId),
                Settings.MonitorLocally);
        }
    }

    /// <summary>Human-readable description of the current output route.</summary>
    public string RouteDescription
    {
        get
        {
            lock (_sync)
            {
                // Both windows poll this a few times a second; enumerating
                // audio endpoints that often is wasteful.
                if (_routeCache is not null && (DateTime.UtcNow - _routeCacheUtc).TotalSeconds < 5)
                {
                    return _routeCache;
                }

                _routeCache = BuildRouteDescription();
                _routeCacheUtc = DateTime.UtcNow;
                return _routeCache;
            }
        }
    }

    /// <summary>Drops the cached route text after the user changes the output.</summary>
    public void InvalidateRoute()
    {
        lock (_sync)
        {
            _routeCache = null;
        }
    }

    private string BuildRouteDescription()
    {
        var id = Settings.OutputDeviceId;

        if (id is null)
        {
            var feeder = AudioRoute.FindBestFeeder();
            return feeder is null
                ? "Automatic (speakers)"
                : $"Automatic ({feeder.Name})";
        }

        if (id.Length == 0)
        {
            return "Speakers";
        }

        var endpoint = AudioRoute.RenderEndpoints()
            .FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));

        if (endpoint is null)
        {
            return "Speakers (saved device missing)";
        }

        return AudioRoute.IsVirtualFeeder(endpoint.Name)
            ? endpoint.Name + " (virtual mic)"
            : endpoint.Name;
    }

    public void Speak(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        _service.Enqueue(Snapshot(text));
        Save();
    }

    public void Stop() => _service.Stop();

    public void Save()
    {
        lock (_sync)
        {
            Settings.Save();
        }
    }

    public void RequestOverlayToggle() => OverlayToggleRequested?.Invoke();

    /// <summary>Asks the front-end to hide the panel (used when the game starts).</summary>
    public void RequestOverlayHide() => OverlayHideRequested?.Invoke();

    public event Action? OverlayHideRequested;

    /// <summary>
    /// Publishes the status file and, while the game is running and nothing is
    /// queued, releases the working set so the tray app stays small.
    /// </summary>
    private void Maintain()
    {
        try
        {
            WriteStatus();
        }
        catch
        {
            // Status is cosmetic.
        }

        if (!_game.IsRunning || _service.IsSpeaking || _service.QueuedCount > 0)
        {
            return;
        }

        if ((DateTime.UtcNow - _lastTrimUtc).TotalSeconds < 20)
        {
            return;
        }

        _lastTrimUtc = DateTime.UtcNow;
        MemoryTrim.Trim();
    }

    /// <summary>Publishes the status file the UE4SS mod can read.</summary>
    public void WriteStatus()
    {
        _watcher.WriteStatus(
            _service.IsSpeaking,
            _service.QueuedCount,
            _service.LastSpoken,
            _service.LastVoice,
            _service.LastError,
            RouteDescription);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _statusTimer.Dispose();
        _game.Dispose();
        _watcher.Dispose();
        _service.Dispose();
        _sink.Dispose();
    }
}
