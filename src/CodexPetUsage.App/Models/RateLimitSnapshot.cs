namespace CodexPetUsage.App.Models;

public sealed record RateLimitSnapshot(
    double UsedPercent,
    long WindowDurationMinutes,
    DateTimeOffset ResetsAtUtc,
    string? LimitId,
    string? LimitName,
    string SourcePath,
    bool UsedFallback,
    DateTimeOffset UpdatedAtUtc)
{
    public int RemainingPercent => Math.Clamp(
        (int)Math.Round(100d - UsedPercent, MidpointRounding.AwayFromZero),
        0,
        100);
}

public enum RateLimitConnectionState
{
    Connecting,
    Connected,
    CodexNotFound,
    NotLoggedIn,
    NoData,
    Disconnected,
}
