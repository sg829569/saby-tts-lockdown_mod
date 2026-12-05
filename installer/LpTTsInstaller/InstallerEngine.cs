using System.Diagnostics;

namespace LpTTsSetup;

/// <summary>
/// Copies the bundled app to the Desktop and the bundled Lua mod into the
/// game's UE4SS Mods folder. No registry writes, no elevation, no game files
/// touched apart from the lp-tts mod folder.
/// </summary>
public sealed class InstallerEngine
{
    public const string AppExeName = "LpTTs.exe";
    public const string ModFolderName = GameLocator.ModFolderName;

    public InstallState Install(string selectedGamePath, string desktopDirectory, IProgress<string>? progress = null)
    {
        var game = GameLocator.TryCreate(selectedGamePath)
            ?? throw new InstallException(GameLocator.Explain(selectedGamePath));

        if (!game.Ue4ssInstalled)
        {
            throw new InstallException(
                "UE4SS was not found next to the game." + Environment.NewLine + Environment.NewLine +
                "Install UE4SS into:" + Environment.NewLine +
                game.Win64Directory + Environment.NewLine + Environment.NewLine +
                "then run this setup again.");
        }

        if (!Directory.Exists(desktopDirectory))
        {
            Directory.CreateDirectory(desktopDirectory);
        }

        progress?.Report("Game: " + game.GameRoot);
        progress?.Report("Mods: " + game.ModsDirectory);

        var payload = Payload.ExtractToTemp();
        try
        {
            var sourceApp = Path.Combine(payload, "app", AppExeName);
            var sourceMod = Path.Combine(payload, "mod", ModFolderName);

            if (!File.Exists(sourceApp))
            {
                throw new InstallException("The setup payload is missing " + AppExeName + ".");
            }

            if (!Directory.Exists(sourceMod))
            {
                throw new InstallException("The setup payload is missing the lp-tts mod.");
            }

            try
            {
                Directory.CreateDirectory(game.ModsDirectory);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new InstallException(
                    "Could not create the UE4SS Mods folder:" + Environment.NewLine +
                    game.ModsDirectory + Environment.NewLine + Environment.NewLine +
                    "If the game is in Program Files, run this setup as administrator " +
                    "or move the Steam library somewhere writable.", ex);
            }

            string? backup = null;
            if (Directory.Exists(game.ModPath))
            {
                backup = BackupDirectory(game.ModPath);
                progress?.Report("Backed up the previous mod -> " + backup);
            }

            progress?.Report("Installing mod -> " + game.ModPath);
            try
            {
                ReplaceDirectory(sourceMod, game.ModPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new InstallException(
                    "Could not write the mod into the game folder." + Environment.NewLine +
                    "Close LOCKDOWN Protocol and any UE4SS console, then try again.", ex);
            }

            var exePath = Path.Combine(desktopDirectory, AppExeName);
            if (File.Exists(exePath))
            {
                var backupExe = BackupFile(exePath);
                progress?.Report("Backed up the previous app -> " + backupExe);
            }

            progress?.Report("Installing app -> " + exePath);
            try
            {
                File.Copy(sourceApp, exePath, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new InstallException(
                    "Could not replace " + exePath + "." + Environment.NewLine +
                    "Close LpTTs (right-click its tray icon -> Exit), then try again.", ex);
            }

            var state = new InstallState
            {
                Version = typeof(InstallerEngine).Assembly.GetName().Version?.ToString() ?? "1.0.0",
                InstalledAt = DateTimeOffset.Now.ToString("O"),
                GamePath = game.GameRoot,
                ModPath = game.ModPath,
                ExePath = exePath,
                BackupPath = backup,
            };
            state.Save();

            progress?.Report("Done.");
            return state;
        }
        finally
        {
            TryDeleteDirectory(payload);
        }
    }

    public void Uninstall(bool removeSettings, IProgress<string>? progress = null)
    {
        var state = InstallState.Load()
            ?? throw new InstallException(
                "No lp-tts install record was found, so there is nothing to uninstall.");

        if (IsSafeModPath(state.ModPath) && Directory.Exists(state.ModPath))
        {
            progress?.Report("Removing mod -> " + state.ModPath);
            try
            {
                Directory.Delete(state.ModPath, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new InstallException(
                    "Could not remove the mod folder. Close LOCKDOWN Protocol and try again.", ex);
            }
        }
        else
        {
            progress?.Report("Mod folder already gone.");
        }

        if (IsSafeExePath(state.ExePath) && File.Exists(state.ExePath))
        {
            progress?.Report("Removing app -> " + state.ExePath);
            try
            {
                File.Delete(state.ExePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new InstallException(
                    "Could not remove " + state.ExePath + "." + Environment.NewLine +
                    "Close LpTTs (right-click its tray icon -> Exit), then try again.", ex);
            }
        }
        else
        {
            progress?.Report("Desktop app already gone.");
        }

        InstallState.Delete();

        if (removeSettings)
        {
            var settings = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "lp-tts");

            if (Directory.Exists(settings))
            {
                progress?.Report("Removing settings and backups -> " + settings);
                try
                {
                    Directory.Delete(settings, true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    throw new InstallException(
                        "Removed the app and mod, but could not remove the settings folder: " +
                        settings, ex);
                }
            }
        }

        progress?.Report("Done.");
    }

    public static void Launch(InstallState state)
    {
        if (!File.Exists(state.ExePath))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = state.ExePath,
            WorkingDirectory = Path.GetDirectoryName(state.ExePath) ?? string.Empty,
            UseShellExecute = true,
        });
    }

    private static void ReplaceDirectory(string source, string target)
    {
        if (Directory.Exists(target))
        {
            Directory.Delete(target, true);
        }

        CopyDirectory(source, target);
    }

    private static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);

        foreach (var file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
        }

        foreach (var directory in Directory.EnumerateDirectories(source))
        {
            CopyDirectory(directory, Path.Combine(target, Path.GetFileName(directory)));
        }
    }

    private static string BackupDirectory(string source)
    {
        var root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "lp-tts",
            "backups");

        Directory.CreateDirectory(root);
        var backup = UniquePath(root, "lp-tts-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        CopyDirectory(source, backup);
        return backup;
    }

    private static string BackupFile(string source)
    {
        var root = Path.Combine(InstallState.Folder, "backups");
        Directory.CreateDirectory(root);
        var backup = UniquePath(root, Path.GetFileNameWithoutExtension(source) + "-" +
            DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".exe");
        File.Copy(source, backup, true);
        return backup;
    }

    private static string UniquePath(string root, string name)
    {
        var path = Path.Combine(root, name);
        if (!Directory.Exists(path) && !File.Exists(path))
        {
            return path;
        }

        for (int i = 2; ; i++)
        {
            var candidate = Path.Combine(root, name + "-" + i);
            if (!Directory.Exists(candidate) && !File.Exists(candidate))
            {
                return candidate;
            }
        }
    }

    private static bool IsSafeModPath(string path)
    {
        try
        {
            return string.Equals(Path.GetFileName(path), ModFolderName, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(Path.GetFileName(Path.GetDirectoryName(path)), "Mods",
                       StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsSafeExePath(string path)
    {
        try
        {
            return string.Equals(Path.GetFileName(path), AppExeName, StringComparison.OrdinalIgnoreCase) &&
                   !string.IsNullOrEmpty(Path.GetDirectoryName(path));
        }
        catch
        {
            return false;
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try { Directory.Delete(path, true); } catch { }
    }
}
