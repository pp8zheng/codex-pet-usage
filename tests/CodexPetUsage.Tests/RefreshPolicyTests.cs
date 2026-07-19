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
    public void RefreshIsThrottledBeforeOneMinute()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.False(RefreshPolicy.IsAutomaticRefreshDue(now, now.AddSeconds(59)));
    }

    [Fact]
    public void RefreshIsDueAtOneMinute()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.True(RefreshPolicy.IsAutomaticRefreshDue(now, now.AddMinutes(1)));
    }

    [Fact]
    public void CountdownDisplayIsThrottledBeforeTenMinutes()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.False(RefreshPolicy.IsCountdownDisplayRefreshDue(now, now.AddMinutes(9).AddSeconds(59)));
    }

    [Fact]
    public void CountdownDisplayIsDueAtTenMinutes()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.True(RefreshPolicy.IsCountdownDisplayRefreshDue(now, now.AddMinutes(10)));
    }
}
