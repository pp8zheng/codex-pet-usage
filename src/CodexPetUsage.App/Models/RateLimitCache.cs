namespace CodexPetUsage.App.Models;

public sealed record RateLimitCache(
    int RemainingPercent,
    long WindowDurationMinutes,
    DateTimeOffset ResetsAtUtc,
    DateTimeOffset LastSuccessfulUpdateUtc,
    string? LimitId,
    string SourcePath)
{
    public RateLimitSnapshot ToSnapshot() => new(
        100 - Math.Clamp(RemainingPercent, 0, 100),
        WindowDurationMinutes,
        ResetsAtUtc,
        LimitId,
        null,
        SourcePath,
        false,
        LastSuccessfulUpdateUtc);

    public static RateLimitCache FromSnapshot(RateLimitSnapshot snapshot) => new(
        snapshot.RemainingPercent,
        snapshot.WindowDurationMinutes,
        snapshot.ResetsAtUtc,
        snapshot.UpdatedAtUtc,
        snapshot.LimitId,
        snapshot.SourcePath);
}
