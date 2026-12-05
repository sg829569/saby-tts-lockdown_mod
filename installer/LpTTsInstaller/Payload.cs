using System.IO.Compression;
using System.Reflection;

namespace LpTTsSetup;

/// <summary>
/// Reads the app + mod bundle that is embedded in the setup executable.
/// </summary>
public static class Payload
{
    private const string ResourceName = "LpTTsInstaller.payload.zip";

    public static string ExtractToTemp()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var resource = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InstallException(
                "This setup file has no payload. Rebuild it with tools/build-installer.ps1.");

        var temp = Path.Combine(Path.GetTempPath(), "lp-tts-setup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);

        var zip = Path.Combine(temp, "payload.zip");
        using (var file = File.Create(zip))
        {
            resource.CopyTo(file);
        }

        var output = Path.Combine(temp, "payload");
        try
        {
            ZipFile.ExtractToDirectory(zip, output);
        }
        catch
        {
            TryDeleteDirectory(temp);
            throw;
        }
        finally
        {
            try { File.Delete(zip); } catch { }
        }

        return output;
    }

    private static void TryDeleteDirectory(string path)
    {
        try { Directory.Delete(path, true); } catch { }
    }
}

/// <summary>An expected setup failure with a message that is safe to show.</summary>
public sealed class InstallException : Exception
{
    public InstallException(string message) : base(message) { }
    public InstallException(string message, Exception inner) : base(message, inner) { }
}
