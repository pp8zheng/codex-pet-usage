using System.Text.Json;

namespace CodexPetUsage.WindowProbe;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var watchSeconds = ParseWatchSeconds(args);
        var outputPath = ParseOutputPath(args) ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CodexPetUsage",
            "logs",
            "window-probe.json");

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };

        var initialWindows = WindowEnumerator.Enumerate();
        using var watcher = new EventWatcher();
        watcher.Start();

        Console.WriteLine($"Found {initialWindows.Count} top-level windows.");
        Console.WriteLine($"Watching window events for {watchSeconds} seconds. Press Ctrl+C to stop early.");

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(watchSeconds), cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            // The partial capture is still useful.
        }

        watcher.Stop();
        var report = new WindowProbeReport(
            CapturedAtUtc: DateTimeOffset.UtcNow,
            WatchDurationSeconds: watchSeconds,
            Windows: WindowEnumerator.Enumerate(),
            Events: watcher.Snapshot());

        await File.WriteAllTextAsync(
            outputPath,
            JsonSerializer.Serialize(report, JsonOptions),
            CancellationToken.None);

        Console.WriteLine($"Captured {report.Events.Count} events.");
        Console.WriteLine(outputPath);
        return 0;
    }

    private static int ParseWatchSeconds(string[] args)
    {
        var index = Array.IndexOf(args, "--watch-seconds");
        return index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out var seconds)
            ? Math.Clamp(seconds, 1, 600)
            : 30;
    }

    private static string? ParseOutputPath(string[] args)
    {
        var index = Array.IndexOf(args, "--output");
        return index >= 0 && index + 1 < args.Length ? Path.GetFullPath(args[index + 1]) : null;
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };
}

internal sealed record WindowProbeReport(
    DateTimeOffset CapturedAtUtc,
    int WatchDurationSeconds,
    IReadOnlyList<WindowInfo> Windows,
    IReadOnlyList<WindowEventInfo> Events);

