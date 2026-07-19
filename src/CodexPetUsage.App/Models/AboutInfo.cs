namespace CodexPetUsage.App.Models;

public sealed record AboutInfo(
    string Version,
    RateLimitConnectionState ConnectionState,
    long? WindowDurationMinutes,
    DateTimeOffset? LastSuccessfulUpdateUtc);
