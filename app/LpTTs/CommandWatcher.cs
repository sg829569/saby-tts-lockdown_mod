using System.Text;

namespace LpTTs;

/// <summary>
/// Polls %LOCALAPPDATA%\lp-tts\commands for phrases written by the in-game
/// panel, and publishes a small status file the panel can display.
/// </summary>
public sealed class CommandWatcher : IDisposable
{
    private readonly string _commandsDir;
    private readonly string _statusPath;
    private readonly System.Threading.Timer _timer;
    private readonly Dictionary<string, (long Length, DateTime SeenUtc)> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _pendingLock = new();
    private bool _disposed;

    public event Action<string>? SpeakRequested;
    public event Action? StopRequested;
    public event Action? ToggleRequested;

    public CommandWatcher()
    {
        var root = AppSettings.Folder;
        _commandsDir = Path.Combine(root, "commands");
        _statusPath = Path.Combine(root, "status.txt");
        Directory.CreateDirectory(_commandsDir);
        _timer = new System.Threading.Timer(_ => Poll(), null, 250, 150);
    }

    private void Poll()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            if (File.Exists(Path.Combine(_commandsDir, "stop.txt")))
            {
                TryDelete(Path.Combine(_commandsDir, "stop.txt"));
                StopRequested?.Invoke();
            }

            if (File.Exists(Path.Combine(_commandsDir, "toggle.txt")))
            {
                TryDelete(Path.Combine(_commandsDir, "toggle.txt"));
                ToggleRequested?.Invoke();
            }

            foreach (var path in Directory.EnumerateFiles(_commandsDir, "*.txt")
                         .Where(p => !IsControlFile(p))
                         .OrderBy(p => Path.GetFileName(p), StringComparer.Ordinal))
            {
                long length;
                try { length = new FileInfo(path).Length; }
                catch { continue; }

                var now = DateTime.UtcNow;
                bool ready = false;

                lock (_pendingLock)
                {
                    if (_pending.TryGetValue(path, out var prev) && prev.Length == length)
                    {
                        if ((now - prev.SeenUtc).TotalMilliseconds >= 120)
                        {
                            ready = true;
                            _pending.Remove(path);
                        }
                    }
                    else
                    {
                        _pending[path] = (length, now);
                    }
                }

                if (!ready)
                {
                    continue;
                }

                try
                {
                    var text = File.ReadAllText(path, Encoding.UTF8).Trim();
                    File.Delete(path);
                    if (text.Length > 0)
                    {
                        SpeakRequested?.Invoke(text);
                    }
                }
                catch (IOException)
                {
                    // Still locked; the next tick tries again.
                }
                catch
                {
                    TryDelete(path);
                }
            }
        }
        catch
        {
            // Never let the watcher take the app down.
        }
    }

    public void WriteStatus(
        bool speaking,
        int queued,
        string lastSpoken,
        string lastVoice,
        string lastError,
        string route)
    {
        try
        {
            var sb = new StringBuilder();
            sb.Append("speaking=").Append(speaking ? '1' : '0').Append('\n');
            sb.Append("queued=").Append(queued).Append('\n');
            sb.Append("out=").Append(OneLine(route)).Append('\n');
            sb.Append("voice=").Append(OneLine(lastVoice)).Append('\n');
            sb.Append("last=").Append(OneLine(lastSpoken)).Append('\n');
            sb.Append("error=").Append(OneLine(lastError)).Append('\n');
            sb.Append("updated=").Append(DateTimeOffset.UtcNow.ToUnixTimeSeconds()).Append('\n');

            var tmp = _statusPath + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            File.Move(tmp, _statusPath, true);
        }
        catch
        {
            // Status is cosmetic.
        }
    }

    private static bool IsControlFile(string path)
    {
        var name = Path.GetFileName(path);
        return string.Equals(name, "stop.txt", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "toggle.txt", StringComparison.OrdinalIgnoreCase);
    }

    private static string OneLine(string value) =>
        value.Replace('\r', ' ').Replace('\n', ' ').Trim();

    private static void TryDelete(string path)
    {
        try { File.Delete(path); } catch { }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Dispose();
    }
}
