using System.Diagnostics;

namespace PrintSwitchPro.Windows;

/// <summary>
/// Process discovery without EnumWindows (Defender false positives in 3.0.3).
/// Combines: running windowed processes, running installed apps (even without
/// MainWindowHandle — e.g. Win11 Notepad), Start Menu / system apps, mappings.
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
        "ApplicationFrameHost",
        "SystemSettings",
        "ShellExperienceHost",
        "StartMenuExperienceHost",
        "SearchHost",
        "RuntimeBroker",
        "TextInputHost",
    };

    private static IReadOnlyList<string>? _installedCache;
    private static DateTime _installedCacheAt;

    /// <summary>
    /// Names shown in the main list: running apps + installed apps + extras (mappings).
    /// </summary>
    public static IReadOnlyList<string> GetMappableProcessNames(IEnumerable<string>? extraNames = null)
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var installed = GetInstalledProcessNamesCached();
        var installedSet = new HashSet<string>(installed, StringComparer.OrdinalIgnoreCase);

        // Always show installed / well-known apps (Notepad etc.) even when not running.
        foreach (var name in installed)
        {
            names.Add(name);
        }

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

                if (process.SessionId != currentSession)
                {
                    continue;
                }

                var hasWindow = false;
                try
                {
                    hasWindow = process.MainWindowHandle != IntPtr.Zero;
                }
                catch
                {
                    // ignore
                }

                // Win11 Store apps sometimes report no MainWindowHandle while running.
                // Still list them if they match an installed app name.
                if (hasWindow || installedSet.Contains(process.ProcessName))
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

    public static void InvalidateInstalledCache()
        => _installedCache = null;

    private static IReadOnlyList<string> GetInstalledProcessNamesCached()
    {
        if (_installedCache is not null && DateTime.UtcNow - _installedCacheAt < TimeSpan.FromMinutes(5))
        {
            return _installedCache;
        }

        try
        {
            _installedCache = InstalledAppsScanner.GetInstalledProcessNames();
        }
        catch
        {
            _installedCache = ["notepad", "mspaint", "write", "calc"];
        }

        _installedCacheAt = DateTime.UtcNow;
        return _installedCache;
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
