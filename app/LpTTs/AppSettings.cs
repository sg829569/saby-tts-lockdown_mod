using System.Text.Json;

namespace LpTTs;

/// <summary>User settings, persisted next to the queue in %LOCALAPPDATA%\lp-tts.</summary>
public sealed class AppSettings
{
    public string? Voice { get; set; }
    public int Rate { get; set; } = 0;
    public int Volume { get; set; } = 100;
    public bool PlayLocally { get; set; } = true;
    public bool SendToGame { get; set; }
    public bool CloseToTray { get; set; } = true;

    /// <summary>
    /// Where speech is played.
    /// null  = automatic (use a virtual-mic feeder such as Voicemod if present)
    /// ""    = the system default speakers
    /// other = a specific endpoint id (see AudioRoute).
    /// </summary>
    public string? OutputDeviceId { get; set; }

    /// <summary>Cached friendly name for the chosen endpoint (display only).</summary>
    public string? OutputDeviceName { get; set; }

    /// <summary>Also play on the default speakers when routing into a virtual mic.</summary>
    public bool MonitorLocally { get; set; } = true;

    /// <summary>Hide the main window automatically when the game starts.</summary>
    public bool HideWindowOnGame { get; set; } = true;

    /// <summary>Hide the floating panel automatically when the game starts.</summary>
    public bool HideOverlayOnGame { get; set; }

    /// <summary>Last overlay window position; null until the user moves it.</summary>
    public int? OverlayX { get; set; }
    public int? OverlayY { get; set; }

    public static string Folder =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "lp-tts");

    public static string FilePath => Path.Combine(Folder, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded is not null)
                {
                    // Older builds exposed SAPI's "Microsoft X Desktop" names.
                    // The merged list uses the shorter OneCore names, so drop a
                    // stale legacy choice and let the preferred voice apply.
                    if (!string.IsNullOrWhiteSpace(loaded.Voice) &&
                        loaded.Voice.Contains(" Desktop", StringComparison.OrdinalIgnoreCase))
                    {
                        loaded.Voice = null;
                    }

                    return loaded;
                }
            }
        }
        catch
        {
            // Corrupt settings should never stop the app from starting.
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(FilePath, json);
        }
        catch
        {
            // Settings are a convenience; ignore disk errors.
        }
    }
}

/// <summary>A queued phrase, with a snapshot of the settings at queue time.</summary>
public sealed record SpeakRequest(
    string Text,
    string? Voice,
    int Rate,
    int Volume,
    bool PlayLocally,
    bool SendToGame,
    string? OutputDeviceId = null,
    bool MonitorLocally = false);
