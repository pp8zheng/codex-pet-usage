namespace CodexPetUsage.App.Utilities;

public static class RefreshPolicy
{
    public static readonly TimeSpan MinimumAutomaticInterval = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan CountdownDisplayInterval = TimeSpan.FromMinutes(10);

    public static bool IsAutomaticRefreshDue(DateTimeOffset? lastAttemptUtc, DateTimeOffset nowUtc)
    {
        return lastAttemptUtc is null || nowUtc - lastAttemptUtc.Value >= MinimumAutomaticInterval;
    }

    public static bool IsCountdownDisplayRefreshDue(DateTimeOffset? lastUpdateUtc, DateTimeOffset nowUtc)
    {
        return lastUpdateUtc is null || nowUtc - lastUpdateUtc.Value >= CountdownDisplayInterval;
    }
}
