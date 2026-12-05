using Microsoft.Win32;
using System.Text.RegularExpressions;

namespace LpTTsSetup;

/// <summary>
/// Where the game and its UE4SS loader live on disk.
/// </summary>
public sealed record GameLocation(
    string GameRoot,
    string Win64Directory,
    string Ue4ssDirectory,
    string ModsDirectory,
    bool Ue4ssInstalled)
{
    public string ModPath => Path.Combine(ModsDirectory, GameLocator.ModFolderName);
}

/// <summary>
/// Finds LOCKDOWN Protocol through Steam, or validates a folder the user
/// picked. Nothing is written here.
/// </summary>
public static partial class GameLocator
{
    public const string ModFolderName = "lp-tts";
    public const string ShippingExe = "LockdownProtocol-Win64-Shipping.exe";

    public static GameLocation? Detect()
    {
        foreach (var library in SteamLibraries())
        {
            var common = Path.Combine(library, "steamapps", "common");
            var game = FindChildDirectory(common, "lockdown protocol");
            if (game is null)
            {
                continue;
            }

            var location = TryCreate(game.FullName);
            if (location is not null)
            {
                return location;
            }
        }

        return null;
    }

    /// <summary>
    /// Accepts the game root, the <c>LockdownProtocol</c> folder, the Win64
    /// folder, the <c>ue4ss</c> folder or the Mods folder itself.
    /// </summary>
    public static GameLocation? TryCreate(string? selectedPath)
    {
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return null;
        }

        string full;
        try
        {
            full = Path.GetFullPath(selectedPath.Trim().Trim('"'));
        }
        catch
        {
            return null;
        }

        if (!Directory.Exists(full))
        {
            return null;
        }

        foreach (var win64 in Win64Candidates(full))
        {
            if (!Directory.Exists(win64) ||
                !File.Exists(Path.Combine(win64, ShippingExe)))
            {
                continue;
            }

            var ue4ss = Path.Combine(win64, "ue4ss");
            var mods = Path.Combine(ue4ss, "Mods");
            // UE4SS ships either as Win64\ue4ss\UE4SS.dll (this modpack) or
            // Win64\UE4SS.dll (plain zip layout). Accept both.
            bool installed = File.Exists(Path.Combine(ue4ss, "UE4SS.dll")) ||
                             File.Exists(Path.Combine(win64, "UE4SS.dll"));

            if (!installed && !Directory.Exists(mods))
            {
                continue;
            }

            var root = FindGameRoot(win64) ?? win64;
            return new GameLocation(root, win64, ue4ss, mods, installed);
        }

        return null;
    }

    /// <summary>Readable reason for the UI when <see cref="TryCreate"/> fails.</summary>
    public static string Explain(string? selectedPath)
    {
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return "Pick your LOCKDOWN Protocol folder first.";
        }

        if (!Directory.Exists(selectedPath))
        {
            return "That folder does not exist.";
        }

        var location = TryCreate(selectedPath);
        if (location is null)
        {
            return "Could not find LockdownProtocol-Win64-Shipping.exe. " +
                   "Pick the folder that contains it, usually " +
                   @"...\LOCKDOWN Protocol\LockdownProtocol\Binaries\Win64.";
        }

        if (!location.Ue4ssInstalled)
        {
            return "UE4SS was not found next to the game. Install UE4SS into " +
                   location.Win64Directory + " first, then run this setup again.";
        }

        return "Ready.";
    }

    private static IEnumerable<string> Win64Candidates(string selected)
    {
        // The user pointed at ...\Win64\ue4ss\Mods.
        if (string.Equals(Path.GetFileName(selected), "Mods", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(Path.GetFileName(Path.GetDirectoryName(selected)), "ue4ss", StringComparison.OrdinalIgnoreCase))
        {
            yield return Path.GetDirectoryName(Path.GetDirectoryName(selected))!;
        }

        // ...\Win64\ue4ss
        if (string.Equals(Path.GetFileName(selected), "ue4ss", StringComparison.OrdinalIgnoreCase))
        {
            yield return Path.GetDirectoryName(selected)!;
        }

        // ...\Win64
        if (string.Equals(Path.GetFileName(selected), "Win64", StringComparison.OrdinalIgnoreCase))
        {
            yield return selected;
        }

        // ...\LOCKDOWN Protocol  (game root)
        yield return Path.Combine(selected, "LockdownProtocol", "Binaries", "Win64");

        // ...\LOCKDOWN Protocol\LockdownProtocol
        yield return Path.Combine(selected, "Binaries", "Win64");

        // Steam may install a differently-cased game folder; just look two
        // levels down for a Binaries/Win64 pair.
        foreach (var child in SafeDirectories(selected))
        {
            if (string.Equals(child.Name, "Binaries", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            yield return Path.Combine(child.FullName, "Binaries", "Win64");
        }
    }

    private static string? FindGameRoot(string win64)
    {
        // ...\LOCKDOWN Protocol\LockdownProtocol\Binaries\Win64
        var binaries = Directory.GetParent(win64);
        var game = binaries?.Parent;
        var root = game?.Parent;
        if (root is not null && File.Exists(Path.Combine(win64, ShippingExe)))
        {
            return root.FullName;
        }

        return null;
    }

    private static IEnumerable<string> SteamLibraries()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var candidates = new List<string>();

        foreach (var steam in SteamRoots())
        {
            // libraryfolders.vdf usually has the real casing; the registry value
            // is often lower-case. Add the libraries first so the UI shows a
            // readable path, then the root as a fallback.
            var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            foreach (var library in ReadLibraryFolders(vdf))
            {
                if (seen.Add(library))
                {
                    candidates.Add(library);
                }
            }

            if (seen.Add(steam))
            {
                candidates.Add(steam);
            }
        }

        foreach (var fallback in new[]
                 {
                     @"C:\Program Files (x86)\Steam",
                     @"C:\Program Files\Steam",
                     @"D:\SteamLibrary",
                     @"E:\SteamLibrary",
                     @"D:\Steam",
                     @"E:\Steam",
                 })
        {
            if (seen.Add(fallback))
            {
                candidates.Add(fallback);
            }
        }

        return candidates;
    }

    private static IEnumerable<string> SteamRoots()
    {
        foreach (var value in new[]
                 {
                     ReadRegistry(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath"),
                     ReadRegistry(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
                     ReadRegistry(Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath"),
                 })
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            var path = value.Replace('/', '\\').TrimEnd('\\');
            if (Directory.Exists(path))
            {
                yield return path;
            }
        }
    }

    private static string? ReadRegistry(RegistryKey hive, string key, string name)
    {
        try
        {
            using var sub = hive.OpenSubKey(key);
            return sub?.GetValue(name) as string;
        }
        catch
        {
            return null;
        }
    }

    private static IEnumerable<string> ReadLibraryFolders(string vdf)
    {
        string text;
        try
        {
            if (!File.Exists(vdf))
            {
                yield break;
            }

            text = File.ReadAllText(vdf);
        }
        catch
        {
            yield break;
        }

        foreach (Match match in LibraryPathRegex().Matches(text))
        {
            var path = match.Groups[1].Value.Replace(@"\\", @"\").TrimEnd('\\');
            if (Directory.Exists(path))
            {
                yield return path;
            }
        }
    }

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex LibraryPathRegex();

    private static DirectoryInfo? FindChildDirectory(string parent, string name)
    {
        try
        {
            var directory = new DirectoryInfo(parent);
            return directory.Exists
                ? directory.EnumerateDirectories()
                    .FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase))
                : null;
        }
        catch
        {
            return null;
        }
    }

    private static IEnumerable<DirectoryInfo> SafeDirectories(string path)
    {
        try
        {
            return new DirectoryInfo(path).EnumerateDirectories().ToArray();
        }
        catch
        {
            return Array.Empty<DirectoryInfo>();
        }
    }
}
