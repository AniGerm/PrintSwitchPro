using System.Diagnostics;

namespace PrintSwitchPro.Windows;

internal static class ProcessScanner
{
    private static readonly HashSet<string> IgnoredProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Idle",
        "System",
        "Registry",
        "Memory Compression",
        "csrss",
        "smss",
        "wininit",
        "services",
        "lsass",
        "svchost",
        "fontdrvhost",
        "dwm",
        "conhost",
        "RuntimeBroker",
        "SearchHost",
        "StartMenuExperienceHost",
        "ShellExperienceHost",
        "TextInputHost",
        "LockApp",
        "SecurityHealthSystray",
        "SecurityHealthService",
    };

    /// <summary>
    /// Visible top-level window processes (via EnumWindows) plus optional extra names
    /// (e.g. already mapped apps that are not currently running).
    /// </summary>
    public static IReadOnlyList<string> GetMappableProcessNames(IEnumerable<string>? extraNames = null)
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var shell = NativeMethods.GetShellWindow();
            NativeMethods.EnumWindows((hWnd, _) =>
            {
                try
                {
                    if (!NativeMethods.IsWindowVisible(hWnd) || hWnd == shell)
                    {
                        return true;
                    }

                    var style = NativeMethods.GetWindowLong(hWnd, NativeMethods.GWL_STYLE);
                    if ((style & NativeMethods.WS_VISIBLE) == 0)
                    {
                        return true;
                    }

                    var ex = NativeMethods.GetWindowLong(hWnd, NativeMethods.GWL_EXSTYLE);
                    if ((ex & NativeMethods.WS_EX_TOOLWINDOW) != 0
                        && (ex & NativeMethods.WS_EX_APPWINDOW) == 0)
                    {
                        return true;
                    }

                    var title = new System.Text.StringBuilder(512);
                    _ = NativeMethods.GetWindowText(hWnd, title, title.Capacity);
                    if (string.IsNullOrWhiteSpace(title.ToString()))
                    {
                        return true;
                    }

                    NativeMethods.GetWindowThreadProcessId(hWnd, out uint pid);
                    if (pid == 0)
                    {
                        return true;
                    }

                    using var process = Process.GetProcessById(unchecked((int)pid));
                    var name = process.ProcessName;
                    if (!string.IsNullOrWhiteSpace(name) && !IgnoredProcessNames.Contains(name))
                    {
                        names.Add(name);
                    }
                }
                catch
                {
                    // Process exited or access denied — skip.
                }

                return true;
            }, IntPtr.Zero);
        }
        catch
        {
            // Fall through to MainWindowTitle scan.
        }

        // Fallback / supplement: classic MainWindowTitle scan.
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (string.IsNullOrWhiteSpace(process.ProcessName)
                    || IgnoredProcessNames.Contains(process.ProcessName))
                {
                    continue;
                }

                if (process.MainWindowHandle != IntPtr.Zero
                    && !string.IsNullOrWhiteSpace(process.MainWindowTitle))
                {
                    names.Add(process.ProcessName);
                }
            }
            catch
            {
                // ignore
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

            _ = NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0)
            {
                return null;
            }

            using var process = Process.GetProcessById((int)pid);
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
