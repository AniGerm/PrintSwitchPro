using System.Diagnostics;

namespace PrintSwitchPro.Windows;

/// <summary>
/// Process discovery without EnumWindows/GetWindowLong (those APIs in unsigned
/// builds often trip Windows Defender ML heuristics — 3.0.3 false positive).
/// Uses the same MainWindowHandle approach as the clean 3.0.2 build, plus
/// saved mappings and optional .exe picker on the UI side.
/// </summary>
internal static class ProcessScanner
{
    private static readonly HashSet<string> IgnoredProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Idle",
        "System",
        "Registry",
        "csrss",
        "smss",
        "wininit",
        "services",
        "lsass",
        "svchost",
        "fontdrvhost",
        "dwm",
        "conhost",
    };

    /// <summary>
    /// Windowed processes (MainWindowHandle) plus optional extra names
    /// (e.g. already mapped apps that are not currently running).
    /// </summary>
    public static IReadOnlyList<string> GetMappableProcessNames(IEnumerable<string>? extraNames = null)
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var currentSession = Process.GetCurrentProcess().SessionId;

        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (string.IsNullOrWhiteSpace(process.ProcessName)
                    || IgnoredProcessNames.Contains(process.ProcessName))
                {
                    continue;
                }

                // Same session only — avoids system/service noise.
                if (process.SessionId != currentSession)
                {
                    continue;
                }

                // Documented .NET API only (no EnumWindows) — Defender-friendly like 3.0.2.
                if (process.MainWindowHandle != IntPtr.Zero)
                {
                    names.Add(process.ProcessName);
                }
            }
            catch
            {
                // Access denied / exited — ignore.
            }
            finally
            {
                process.Dispose();
            }
        }

        if (extraNames is not null)
        {
            foreach (var extra in extraNames)
            {
                if (!string.IsNullOrWhiteSpace(extra) && !IgnoredProcessNames.Contains(extra))
                {
                    names.Add(extra.Trim());
                }
            }
        }

        return names.ToList();
    }

    public static string? GetForegroundProcessName()
    {
        try
        {
            var hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
            {
                return null;
            }

            NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0)
            {
                return null;
            }

            using var process = Process.GetProcessById(unchecked((int)pid));
            return process.ProcessName;
        }
        catch
        {
            return null;
        }
    }

    public static string? TryGetProcessNameFromExecutable(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return null;
            }

            return Path.GetFileNameWithoutExtension(path);
        }
        catch
        {
            return null;
        }
    }
}
