using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LpTTs;

/// <summary>
/// Releases the process working set while the app is idle in the background.
///
/// This does not free anything still in use: the pages are already backed by
/// the executable and reload on demand. It keeps the resident size of a tray
/// app from growing just because the speech runtime touched it earlier.
/// </summary>
public static class MemoryTrim
{
    [DllImport("psapi.dll")]
    private static extern bool EmptyWorkingSet(IntPtr process);

    public static void Trim()
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            EmptyWorkingSet(process.Handle);
        }
        catch
        {
            // Trimming is an optimisation; ignore failures.
        }
    }
}
