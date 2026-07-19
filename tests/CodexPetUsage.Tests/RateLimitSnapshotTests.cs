using CodexPetUsage.App.Models;

namespace CodexPetUsage.Tests;

public sealed class RateLimitSnapshotTests
{
    [Theory]
    [InlineData(37, 63)]
    [InlineData(37.4, 63)]
    [InlineData(37.5, 63)]
    [InlineData(-10, 100)]
    [InlineData(130, 0)]
    public void RemainingPercentRoundsAndClamps(double usedPercent, int expected)
    {
        var snapshot = CreateSnapshot(usedPercent);
        Assert.Equal(expected, snapshot.RemainingPercent);
    }

    private static RateLimitSnapshot CreateSnapshot(double usedPercent) => new(
        usedPercent,
        10080,
        DateTimeOffset.UtcNow.AddDays(4),
        "codex",
        "weekly",
        "rateLimitsByLimitId.codex.primary",
        false,
        DateTimeOffset.UtcNow);
}
