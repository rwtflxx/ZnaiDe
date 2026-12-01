using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public sealed class ReportsRulesTests
{
    [Fact]
    public void ValidPeriod_AcceptsSameDayAndFullYear()
    {
        Assert.True(ReportsRules.IsValidPeriod(new DateTime(2026, 11, 1), new DateTime(2026, 11, 1)));
        Assert.True(ReportsRules.IsValidPeriod(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31)));
    }

    [Fact]
    public void InvalidPeriod_RejectsReverseAndLongPeriods()
    {
        Assert.False(ReportsRules.IsValidPeriod(new DateTime(2026, 12, 1), new DateTime(2026, 11, 1)));
        Assert.False(ReportsRules.IsValidPeriod(new DateTime(2010, 1, 1), new DateTime(2026, 1, 1)));
        Assert.False(ReportsRules.IsValidPeriod(new DateTime(1999, 1, 1), new DateTime(1999, 12, 31)));
    }

    [Theory]
    [InlineData(1, 3, "33.33")]
    [InlineData(2, 2, "100")]
    [InlineData(0, 0, "0")]
    [InlineData(3, 2, "100")]
    public void Percentage_IsBoundedAndRounded(int part, int total, string expected) =>
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            ReportsRules.Percentage(part, total));

    [Theory]
    [InlineData(0, 10, 0)]
    [InlineData(5, 10, 50)]
    [InlineData(20, 10, 100)]
    [InlineData(1, 1000, 1)]
    [InlineData(5, 0, 0)]
    public void BarPercent_FitsChart(int value, int max, int expected) =>
        Assert.Equal(expected, ReportsRules.BarPercent(value, max));

    [Fact]
    public void Dashboard_AggregatesMonthlyTypes()
    {
        var dashboard = new ReportsDashboard();
        dashboard.CategoriesByMonth.Add(new ReportsCategoryRow { Year = 2026, Month = 11, Type = "Lost", Count = 2 });
        dashboard.CategoriesByMonth.Add(new ReportsCategoryRow { Year = 2026, Month = 11, Type = "Found", Count = 3 });
        dashboard.CategoriesByMonth.Add(new ReportsCategoryRow { Year = 2026, Month = 12, Type = "Found", Count = 1 });
        dashboard.ConfirmedFoundReturns = 1;
        Assert.Equal(6, dashboard.TotalListings);
        Assert.Equal(4, dashboard.FoundListings);
        Assert.Equal(2, dashboard.LostListings);
        Assert.Equal(25m, dashboard.FoundReturnRate);
        Assert.Equal(5, dashboard.Months[0].Total);
    }
}
