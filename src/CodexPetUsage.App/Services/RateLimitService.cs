using System.IO;
using System.Text.Json;
using CodexPetUsage.App.Models;
using CodexPetUsage.App.Utilities;

namespace CodexPetUsage.App.Services;

public sealed class RateLimitService : IAsyncDisposable
{
    private const long WeeklyTargetMinutes = 10080;
    private readonly AppServerClient client;
    private readonly SemaphoreSlim refreshLock = new(1, 1);
    private bool disposed;

    public RateLimitService(AppServerClient client)
    {
        this.client = client;
        client.NotificationReceived += OnNotificationReceived;
        client.ConnectionClosed += OnConnectionClosed;
    }

    public event Action<RateLimitSnapshot>? SnapshotChanged;
    public event Action<RateLimitConnectionState>? StateChanged;

    public RateLimitSnapshot? Current { get; private set; }

    public DateTimeOffset? LastRefreshAttemptUtc { get; private set; }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        StateChanged?.Invoke(RateLimitConnectionState.Connecting);
        await client.StartAsync(cancellationToken);
        if (!await client.IsLoggedInAsync(cancellationToken))
        {
            StateChanged?.Invoke(RateLimitConnectionState.NotLoggedIn);
            return;
        }

        await RefreshAsync(cancellationToken);
    }

    public Task RefreshAsync(CancellationToken cancellationToken) =>
        RefreshInternalAsync(force: true, cancellationToken);

    public Task RefreshIfDueAsync(CancellationToken cancellationToken) =>
        RefreshInternalAsync(force: false, cancellationToken);

    private async Task RefreshInternalAsync(bool force, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        await refreshLock.WaitAsync(cancellationToken);
        try
        {
            var now = DateTimeOffset.UtcNow;
            if (!force && !RefreshPolicy.IsAutomaticRefreshDue(LastRefreshAttemptUtc, now))
            {
                return;
            }

            LastRefreshAttemptUtc = now;
            var payload = await client.ReadRateLimitsAsync(cancellationToken);
            var snapshot = SelectWeeklyWindow(payload, now);
            if (snapshot is null)
            {
                StateChanged?.Invoke(RateLimitConnectionState.NoData);
                return;
            }

            Current = snapshot;
            Logger.Information(
                $"selected-limit limitId={snapshot.LimitId ?? "(none)"} sourcePath={snapshot.SourcePath} " +
                $"windowDurationMins={snapshot.WindowDurationMinutes} fallback={snapshot.UsedFallback}");
            StateChanged?.Invoke(RateLimitConnectionState.Connected);
            SnapshotChanged?.Invoke(snapshot);
        }
        finally
        {
            refreshLock.Release();
        }
    }

    public static RateLimitSnapshot? SelectWeeklyWindow(JsonElement payload, DateTimeOffset updatedAtUtc)
    {
        var candidates = CollectCandidates(payload).ToArray();
        if (candidates.Length == 0)
        {
            return null;
        }

        var weeklyCandidates = candidates
            .Where(candidate => candidate.WindowDurationMinutes is >= 9000 and <= 11000)
            .OrderBy(candidate => Math.Abs(candidate.WindowDurationMinutes - WeeklyTargetMinutes))
            .ThenByDescending(candidate => string.Equals(candidate.LimitId, "codex", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(candidate => IsWeeklyName(candidate.LimitName))
            .ThenByDescending(candidate => candidate.SourcePath.StartsWith("rateLimitsByLimitId.", StringComparison.Ordinal))
            .ThenBy(candidate => candidate.SourcePath, StringComparer.Ordinal)
            .ToArray();

        var usedFallback = weeklyCandidates.Length == 0;
        var selected = usedFallback
            ? candidates
                .OrderByDescending(candidate => candidate.WindowDurationMinutes)
                .ThenByDescending(candidate => string.Equals(candidate.LimitId, "codex", StringComparison.OrdinalIgnoreCase))
                .First()
            : weeklyCandidates[0];

        return new RateLimitSnapshot(
            selected.UsedPercent,
            selected.WindowDurationMinutes,
            DateTimeOffset.FromUnixTimeSeconds(selected.ResetsAtUnixSeconds),
            selected.LimitId,
            selected.LimitName,
            selected.SourcePath,
            usedFallback,
            updatedAtUtc);
    }

    public async ValueTask DisposeAsync()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        client.NotificationReceived -= OnNotificationReceived;
        client.ConnectionClosed -= OnConnectionClosed;
        refreshLock.Dispose();
        await client.DisposeAsync();
    }

    private static IEnumerable<RateLimitCandidate> CollectCandidates(JsonElement payload)
    {
        if (payload.TryGetProperty("rateLimitsByLimitId", out var buckets) &&
            buckets.ValueKind == JsonValueKind.Object)
        {
            foreach (var bucketProperty in buckets.EnumerateObject())
            {
                foreach (var candidate in ReadSnapshot(
                    bucketProperty.Value,
                    bucketProperty.Name,
                    $"rateLimitsByLimitId.{bucketProperty.Name}"))
                {
                    yield return candidate;
                }
            }
        }

        if (payload.TryGetProperty("rateLimits", out var legacy) && legacy.ValueKind == JsonValueKind.Object)
        {
            foreach (var candidate in ReadSnapshot(legacy, null, "rateLimits"))
            {
                yield return candidate;
            }
        }
    }

    private static IEnumerable<RateLimitCandidate> ReadSnapshot(
        JsonElement snapshot,
        string? keyLimitId,
        string sourcePath)
    {
        var limitId = ReadString(snapshot, "limitId") ?? keyLimitId;
        var limitName = ReadString(snapshot, "limitName");
        foreach (var windowName in new[] { "primary", "secondary" })
        {
            if (!snapshot.TryGetProperty(windowName, out var window) || window.ValueKind != JsonValueKind.Object ||
                !TryReadDouble(window, "usedPercent", out var usedPercent) ||
                !TryReadInt64(window, "windowDurationMins", out var duration) ||
                !TryReadInt64(window, "resetsAt", out var resetsAt))
            {
                continue;
            }

            yield return new RateLimitCandidate(
                usedPercent,
                duration,
                resetsAt,
                limitId,
                limitName,
                $"{sourcePath}.{windowName}");
        }
    }

    private static string? ReadString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private static bool TryReadDouble(JsonElement element, string propertyName, out double value)
    {
        value = default;
        return element.TryGetProperty(propertyName, out var property) &&
            property.ValueKind == JsonValueKind.Number &&
            property.TryGetDouble(out value);
    }

    private static bool TryReadInt64(JsonElement element, string propertyName, out long value)
    {
        value = default;
        return element.TryGetProperty(propertyName, out var property) &&
            property.ValueKind == JsonValueKind.Number &&
            property.TryGetInt64(out value);
    }

    private static bool IsWeeklyName(string? limitName)
    {
        return limitName?.Contains("week", StringComparison.OrdinalIgnoreCase) == true ||
            limitName?.Contains('周') == true;
    }

    private void OnNotificationReceived(string method, JsonElement parameters)
    {
        _ = parameters;
        if (method == "account/rateLimits/updated")
        {
            _ = RefreshAfterNotificationAsync();
        }
    }

    private async Task RefreshAfterNotificationAsync()
    {
        try
        {
            await RefreshAsync(CancellationToken.None);
        }
        catch (Exception exception) when (exception is AppServerProtocolException or IOException or TimeoutException)
        {
            StateChanged?.Invoke(RateLimitConnectionState.Disconnected);
        }
    }

    private void OnConnectionClosed()
    {
        StateChanged?.Invoke(RateLimitConnectionState.Disconnected);
    }

    private sealed record RateLimitCandidate(
        double UsedPercent,
        long WindowDurationMinutes,
        long ResetsAtUnixSeconds,
        string? LimitId,
        string? LimitName,
        string SourcePath);
}
