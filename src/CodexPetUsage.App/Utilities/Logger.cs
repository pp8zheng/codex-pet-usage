using System.IO;
using System.Text.RegularExpressions;

namespace CodexPetUsage.App.Utilities;

public static partial class Logger
{
    private const long MaximumFileBytes = 5 * 1024 * 1024;
    private static readonly object Sync = new();
    private static string? logDirectory;

    public static string LogDirectory => logDirectory ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CodexPetUsage",
        "logs");

    public static void Initialize()
    {
        lock (Sync)
        {
            logDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CodexPetUsage",
                "logs");
            Directory.CreateDirectory(logDirectory);
            foreach (var file in Directory.EnumerateFiles(logDirectory, "app-*.log"))
            {
                if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddDays(-7))
                {
                    File.Delete(file);
                }
            }
        }
    }

    public static void Information(string message) => Write("INF", message);
    public static void Warning(string message) => Write("WRN", message);
    public static void Error(string message) => Write("ERR", message);

    public static string Redact(string value)
    {
        var redacted = SecretQueryRegex().Replace(value, "$1=[REDACTED]");
        redacted = EscapedUserProfileRegex().Replace(redacted, "$1\\\\Users\\\\[USER]");
        redacted = UserProfileRegex().Replace(redacted, "$1\\Users\\[USER]");
        return EmailRegex().Replace(redacted, "[REDACTED_EMAIL]");
    }

    private static void Write(string level, string message)
    {
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(LogDirectory);
                var path = Path.Combine(LogDirectory, $"app-{DateTime.UtcNow:yyyyMMdd}.log");
                if (File.Exists(path) && new FileInfo(path).Length >= MaximumFileBytes)
                {
                    var rolledPath = path + ".1";
                    File.Move(path, rolledPath, true);
                }

                File.AppendAllText(
                    path,
                    $"{DateTimeOffset.UtcNow:O} [{level}] {Redact(message)}{Environment.NewLine}");
            }
        }
        catch (IOException)
        {
            // Logging must never take down the overlay.
        }
        catch (UnauthorizedAccessException)
        {
            // Logging must never take down the overlay.
        }
    }

    [GeneratedRegex("(?i)(access[_-]?token|refresh[_-]?token|token|code|key)=([^&\\s]+)")]
    private static partial Regex SecretQueryRegex();

    [GeneratedRegex("(?i)\\b[A-Z0-9._%+-]+@[A-Z0-9.-]+\\.[A-Z]{2,}\\b")]
    private static partial Regex EmailRegex();

    [GeneratedRegex("(?i)([A-Z]:)\\\\Users\\\\[^\\\\\"\\s]+")]
    private static partial Regex UserProfileRegex();

    [GeneratedRegex("(?i)([A-Z]:)\\\\\\\\Users\\\\\\\\[^\\\\\"\\s]+")]
    private static partial Regex EscapedUserProfileRegex();
}
