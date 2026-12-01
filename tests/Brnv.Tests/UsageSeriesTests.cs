using Brnv.Core;
using Xunit;

namespace Brnv.Tests;

public sealed class UsageSeriesTests
{
    [Fact]
    public void WeeklyBucketsStartOnMondayAcrossYearBoundary()
    {
        var today = new DateOnly(2026, 1, 4);
        var series = UsageSeries.Build([new("a", today, 1, 10), new("a", new(2025, 12, 29), 2, 20)], today, UsagePeriod.Weeks);
        Assert.Equal(8, series.Count);
        Assert.All(series, x => Assert.Equal(DayOfWeek.Monday, x.Start.DayOfWeek));
        Assert.Equal(new DateOnly(2025, 12, 29), series[^1].Start);
        Assert.Equal(3, series[^1].Count);
    }
    [Fact]
    public void WeekAggregatesDevicesAndFillsMissingDays()
    {
        var today = new DateOnly(2026, 12, 1);
        var series = UsageSeries.Build([
            new("a", today, 3, 30), new("b", today, 5, 50),
            new("a", today.AddDays(-6), 2, 20),
            new("a", today.AddDays(-7), 99, 99), new("a", today.AddDays(1), 99, 99)
        ], today, UsagePeriod.Week);
        Assert.Equal(7, series.Count);
        Assert.Equal(10, series.Sum(x => x.Count));
        Assert.Equal(80, series[^1].Characters);
        Assert.Equal(5, series.Count(x => x.Count == 0));
    }
    [Fact]
    public void MonthIncludesLeapDayAndExactlyThirtyDays()
    {
        var today = new DateOnly(2024, 3, 1);
        var series = UsageSeries.Build([new("a", new(2024, 2, 29), 1, 10)], today, UsagePeriod.Month);
        Assert.Equal(30, series.Count);
        Assert.Equal(new DateOnly(2024, 2, 1), series[0].Start);
        Assert.Equal(1, series[^2].Count);
    }
    [Fact]
    public void YearUsesCalendarMonthsAndExcludesFutureDays()
    {
        var today = new DateOnly(2026, 1, 10);
        var series = UsageSeries.Build([new("a", new(2025, 2, 1), 2, 20), new("b", new(2026, 1, 11), 9, 90)], today, UsagePeriod.Year);
        Assert.Equal(12, series.Count);
        Assert.Equal(new DateOnly(2025, 2, 1), series[0].Start);
        Assert.Equal(new DateOnly(2026, 2, 1), series[^1].EndExclusive);
        Assert.Equal(2, series.Sum(x => x.Count));
    }
}
