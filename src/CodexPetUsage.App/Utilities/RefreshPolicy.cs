namespace CodexPetUsage.App.Utilities;

public static class RefreshPolicy
{
    public static readonly TimeSpan MinimumAutomaticInterval = TimeSpan.FromMinutes(5);

    public static bool IsAutomaticRefreshDue(DateTimeOffset? lastAttemptUtc, DateTimeOffset nowUtc)
    {
        return lastAttemptUtc is null || nowUtc - lastAttemptUtc.Value >= MinimumAutomaticInterval;
    }
}
