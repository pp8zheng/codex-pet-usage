namespace CodexPetUsage.App.Utilities;

public static class TimeFormatter
{
    public static string FormatRemaining(DateTimeOffset resetsAtUtc, DateTimeOffset nowUtc)
    {
        var remaining = resetsAtUtc - nowUtc;
        if (remaining <= TimeSpan.Zero)
        {
            return "刷新中";
        }

        if (remaining >= TimeSpan.FromDays(1))
        {
            var days = (int)Math.Floor(remaining.TotalDays);
            var hours = remaining.Hours;
            return $"{days}天{hours}时";
        }

        if (remaining >= TimeSpan.FromHours(1))
        {
            var hours = (int)Math.Floor(remaining.TotalHours);
            return $"{hours}时{remaining.Minutes}分";
        }

        var minutes = Math.Max(1, (int)Math.Floor(remaining.TotalMinutes));
        return $"{minutes}分";
    }
}
