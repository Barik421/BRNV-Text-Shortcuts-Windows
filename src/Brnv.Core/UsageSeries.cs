namespace Brnv.Core;

public enum UsagePeriod { Week, Month, Weeks, Year }
public sealed record UsageBucket(DateOnly Start, DateOnly EndExclusive, long Count, long Characters);
public static class UsageSeries
{
    public static IReadOnlyList<UsageBucket> Build(IEnumerable<UsageDay> source, DateOnly today, UsagePeriod period)
    {
        var days = source.Where(x => x.Day <= today).ToArray();
        var count = period switch { UsagePeriod.Week => 7, UsagePeriod.Month => 30, UsagePeriod.Weeks => 8, _ => 12 };
        var start = period == UsagePeriod.Year
            ? new DateOnly(today.Year, today.Month, 1).AddMonths(-11)
            : period == UsagePeriod.Weeks ? today.AddDays(-((int)today.DayOfWeek + 6) % 7 - 49) : today.AddDays(1 - count);
        return Enumerable.Range(0, count).Select(i =>
        {
            var from = period == UsagePeriod.Year ? start.AddMonths(i) : start.AddDays(i * (period == UsagePeriod.Weeks ? 7 : 1));
            var to = period == UsagePeriod.Year ? from.AddMonths(1) : from.AddDays(period == UsagePeriod.Weeks ? 7 : 1);
            var entries = days.Where(x => x.Day >= from && x.Day < to).ToArray();
            return new UsageBucket(from, to, entries.Sum(x => x.Count), entries.Sum(x => x.Characters));
        }).ToArray();
    }
}
