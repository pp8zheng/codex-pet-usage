using CodexPetUsage.App.Utilities;

namespace CodexPetUsage.Tests;

public sealed class TimeFormatterTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 19, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FormatsDaysAndHours()
    {
        Assert.Equal("4天12时", TimeFormatter.FormatRemaining(Now.AddDays(4).AddHours(12).AddMinutes(59), Now));
    }

    [Fact]
    public void FormatsHoursAndMinutes()
    {
        Assert.Equal("8时25分", TimeFormatter.FormatRemaining(Now.AddHours(8).AddMinutes(25).AddSeconds(59), Now));
    }

    [Fact]
    public void FormatsMinutes()
    {
        Assert.Equal("36分", TimeFormatter.FormatRemaining(Now.AddMinutes(36).AddSeconds(59), Now));
    }

    [Fact]
    public void KeepsPositiveSubMinuteValueVisible()
    {
        Assert.Equal("1分", TimeFormatter.FormatRemaining(Now.AddSeconds(10), Now));
    }

    [Fact]
    public void ExpiredWindowShowsRefreshing()
    {
        Assert.Equal("刷新中", TimeFormatter.FormatRemaining(Now.AddSeconds(-1), Now));
    }

    [Fact]
    public void OffsetAndDaylightSavingDoNotChangeInstantDifference()
    {
        var beforeDst = new DateTimeOffset(2026, 3, 8, 1, 30, 0, TimeSpan.FromHours(-5));
        var afterDst = new DateTimeOffset(2026, 3, 8, 3, 30, 0, TimeSpan.FromHours(-4));
        Assert.Equal("1时0分", TimeFormatter.FormatRemaining(afterDst, beforeDst));
    }
}
