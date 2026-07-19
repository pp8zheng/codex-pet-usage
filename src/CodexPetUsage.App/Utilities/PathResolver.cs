using System.Diagnostics;
using System.IO;

namespace CodexPetUsage.App.Utilities;

public static class PathResolver
{
    public static string? FindCodexExecutable(string? configuredPath)
    {
        if (IsUsable(configuredPath))
        {
            return Path.GetFullPath(configuredPath!);
        }

        var nativeNpmExecutable = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "npm",
            "node_modules",
            "@openai",
            "codex",
            "node_modules",
            "@openai",
            "codex-win32-x64",
            "vendor",
            "x86_64-pc-windows-msvc",
            "bin",
            "codex.exe");
        if (IsUsable(nativeNpmExecutable))
        {
            return nativeNpmExecutable;
        }

        var fromWhere = FindWithWhere();
        if (fromWhere is not null)
        {
            return fromWhere;
        }

        var pathValue = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var directory in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var fileName in new[] { "codex.exe", "codex.cmd" })
            {
                var candidate = Path.Combine(directory.Trim('"'), fileName);
                if (IsUsable(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
            }
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return new[]
            {
                Path.Combine(localAppData, "Microsoft", "WindowsApps", "codex.exe"),
                Path.Combine(appData, "npm", "codex.cmd"),
                Path.Combine(localAppData, "Programs", "codex", "codex.exe"),
            }
            .FirstOrDefault(IsUsable);
    }

    private static string? FindWithWhere()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "where.exe",
                Arguments = "codex",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            });
            if (process is null)
            {
                return null;
            }

            var output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(5000))
            {
                process.Kill(true);
                return null;
            }

            return output
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(path => path.Trim())
                .Where(IsUsable)
                .OrderBy(ExecutablePriority)
                .FirstOrDefault();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static bool IsUsable(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return false;
        }

        var extension = Path.GetExtension(path);
        return extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".cmd", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".bat", StringComparison.OrdinalIgnoreCase);
    }

    private static int ExecutablePriority(string path)
    {
        var isExecutable = Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase);
        var isPackagedPath = path.Contains("\\Program Files\\WindowsApps\\", StringComparison.OrdinalIgnoreCase);
        return (isExecutable, isPackagedPath) switch
        {
            (true, false) => 0,
            (false, _) => 1,
            _ => 2,
        };
    }
}
