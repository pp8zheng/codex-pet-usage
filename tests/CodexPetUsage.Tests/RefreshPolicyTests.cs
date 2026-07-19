using CodexPetUsage.App.Utilities;

namespace CodexPetUsage.Tests;

public sealed class RefreshPolicyTests
{
    [Fact]
    public void FirstRefreshIsDue()
    {
        Assert.True(RefreshPolicy.IsAutomaticRefreshDue(null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RefreshIsThrottledBeforeFiveMinutes()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.False(RefreshPolicy.IsAutomaticRefreshDue(now, now.AddMinutes(4).AddSeconds(59)));
    }

    [Fact]
    public void RefreshIsDueAtFiveMinutes()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.True(RefreshPolicy.IsAutomaticRefreshDue(now, now.AddMinutes(5)));
    }
}
