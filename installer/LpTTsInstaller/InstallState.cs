using System.Text.Json;

namespace LpTTsSetup;

/// <summary>
/// What the last install wrote, so uninstall knows what to remove.
/// Kept under %LOCALAPPDATA%\LpTTsSetup and never touches the registry.
/// </summary>
public sealed class InstallState
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string Version { get; set; } = string.Empty;
    public string InstalledAt { get; set; } = string.Empty;
    public string GamePath { get; set; } = string.Empty;
    public string ModPath { get; set; } = string.Empty;
    public string ExePath { get; set; } = string.Empty;
    public string? BackupPath { get; set; }
    public bool Ue4ssInstalledBySetup { get; set; }
    public string? Ue4ssPath { get; set; }

    public static string Folder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LpTTsSetup");

    public static string FilePath => Path.Combine(Folder, "install.json");

    public static InstallState? Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return null;
            }

            var state = JsonSerializer.Deserialize<InstallState>(File.ReadAllText(FilePath));
            return state is null || string.IsNullOrWhiteSpace(state.ModPath) ? null : state;
        }
        catch
        {
            return null;
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
    }

    public static void Delete()
    {
        try { File.Delete(FilePath); } catch { }
    }
}
