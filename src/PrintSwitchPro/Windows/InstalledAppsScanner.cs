using System.Runtime.InteropServices;

namespace PrintSwitchPro.Windows;

/// <summary>
/// Discovers installed app executables via Start Menu shortcuts and known system paths.
/// File/COM based only — no window enumeration (Defender-friendly).
/// </summary>
internal static class InstalledAppsScanner
{
    private static readonly string[] WellKnownRelativeExes =
    [
        @"System32\notepad.exe",
        @"System32\write.exe",
        @"System32\mspaint.exe",
        @"System32\calc.exe",
        @"System32\cmd.exe",
        @"System32\WindowsPowerShell\v1.0\powershell.exe",
        @"System32\mmc.exe",
        @"SysWOW64\notepad.exe",
    ];

    /// <summary>Process names (without .exe) for installed / well-known apps.</summary>
    public static IReadOnlyList<string> GetInstalledProcessNames()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);

        AddWellKnownSystemApps(names);
        AddFromStartMenuShortcuts(names);
        AddWindowsAppsExecutionAliases(names);

        return names.ToList();
    }

    private static void AddWellKnownSystemApps(ISet<string> names)
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        foreach (var relative in WellKnownRelativeExes)
        {
            var full = Path.Combine(root, relative);
            if (File.Exists(full))
            {
                names.Add(Path.GetFileNameWithoutExtension(full));
            }
        }
    }

    private static void AddWindowsAppsExecutionAliases(ISet<string> names)
    {
        try
        {
            var aliases = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft",
                "WindowsApps");
            if (!Directory.Exists(aliases))
            {
                return;
            }

            foreach (var exe in Directory.EnumerateFiles(aliases, "*.exe", SearchOption.TopDirectoryOnly))
            {
                var name = Path.GetFileNameWithoutExtension(exe);
                if (IsUsefulAppName(name)
                    && !name.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase))
                {
                    names.Add(name);
                }
            }
        }
        catch
        {
            // ignore
        }
    }

    private static void AddFromStartMenuShortcuts(ISet<string> names)
    {
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Windows\Start Menu"),
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                @"Microsoft\Windows\Start Menu"),
        };

        Type? shellType = null;
        object? shell = null;
        try
        {
            shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is not null)
            {
                shell = Activator.CreateInstance(shellType);
            }
        }
        catch
        {
            shell = null;
        }

        try
        {
            foreach (var root in roots.Where(r => !string.IsNullOrWhiteSpace(r) && Directory.Exists(r)).Distinct())
            {
                IEnumerable<string> links;
                try
                {
                    links = Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories);
                }
                catch
                {
                    continue;
                }

                foreach (var link in links)
                {
                    try
                    {
                        var target = ResolveShortcutTarget(shell, link);
                        if (string.IsNullOrWhiteSpace(target))
                        {
                            continue;
                        }

                        // Execution aliases and real exes
                        if (!target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        var name = Path.GetFileNameWithoutExtension(target);
                        if (IsUsefulAppName(name))
                        {
                            names.Add(name);
                        }
                    }
                    catch
                    {
                        // bad shortcut — skip
                    }
                }
            }
        }
        finally
        {
            if (shell is not null && Marshal.IsComObject(shell))
            {
                try
                {
                    Marshal.FinalReleaseComObject(shell);
                }
                catch
                {
                    // ignore
                }
            }
        }
    }

    private static bool IsUsefulAppName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        if (name.Contains("uninstall", StringComparison.OrdinalIgnoreCase)
            || name.Contains("setup", StringComparison.OrdinalIgnoreCase)
            || name.Contains("install", StringComparison.OrdinalIgnoreCase)
            || name.Contains("update", StringComparison.OrdinalIgnoreCase)
            || name.Equals("msiexec", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private static string? ResolveShortcutTarget(object? shell, string linkPath)
    {
        if (shell is null)
        {
            return TryParseLnkTargetPath(linkPath);
        }

        try
        {
            var shortcut = shell.GetType().InvokeMember(
                "CreateShortcut",
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                shell,
                [linkPath]);
            if (shortcut is null)
            {
                return TryParseLnkTargetPath(linkPath);
            }

            try
            {
                var target = shortcut.GetType().InvokeMember(
                    "TargetPath",
                    System.Reflection.BindingFlags.GetProperty,
                    null,
                    shortcut,
                    null) as string;
                return string.IsNullOrWhiteSpace(target) ? TryParseLnkTargetPath(linkPath) : target;
            }
            finally
            {
                if (Marshal.IsComObject(shortcut))
                {
                    Marshal.FinalReleaseComObject(shortcut);
                }
            }
        }
        catch
        {
            return TryParseLnkTargetPath(linkPath);
        }
    }

    /// <summary>
    /// Minimal .lnk target path extraction (ANSI/Unicode LinkInfo) without COM.
    /// Best-effort fallback when WScript.Shell is unavailable.
    /// </summary>
    private static string? TryParseLnkTargetPath(string linkPath)
    {
        try
        {
            var data = File.ReadAllBytes(linkPath);
            if (data.Length < 0x4C || data[0] != 0x4C)
            {
                return null;
            }

            // Prefer unicode string after LinkInfo — search for ".exe" paths
            var text = System.Text.Encoding.Unicode.GetString(data);
            var idx = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            while (idx > 0)
            {
                var start = idx;
                while (start > 0 && text[start - 1] >= 32 && text[start - 1] != '\0')
                {
                    start--;
                }

                var end = idx + 4;
                var candidate = text[start..end].Trim().Trim('\0');
                if (candidate.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    && (candidate.Contains('\\') || candidate.Contains('/')))
                {
                    return candidate;
                }

                idx = text.IndexOf(".exe", idx + 4, StringComparison.OrdinalIgnoreCase);
            }

            // ANSI fallback
            var ansi = System.Text.Encoding.ASCII.GetString(data);
            idx = ansi.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            while (idx > 0)
            {
                var start = idx;
                while (start > 0 && ansi[start - 1] >= 32 && ansi[start - 1] != '\0')
                {
                    start--;
                }

                var end = idx + 4;
                var candidate = ansi[start..end].Trim().Trim('\0');
                if (candidate.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    && candidate.Contains('\\'))
                {
                    return candidate;
                }

                idx = ansi.IndexOf(".exe", idx + 4, StringComparison.OrdinalIgnoreCase);
            }
        }
        catch
        {
            // ignore
        }

        return null;
    }
}
