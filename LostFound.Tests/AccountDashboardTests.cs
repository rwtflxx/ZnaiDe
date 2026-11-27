using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public class AccountDashboardTests
{
    [Fact]
    public void EmptyDashboard_HasZeroCounters()
    {
        var dashboard = new AccountDashboard();
        Assert.Equal(0, dashboard.ActiveCount);
        Assert.Equal(0, dashboard.LostCount);
        Assert.Equal(0, dashboard.FoundCount);
    }

    [Fact]
    public void Dashboard_CountsListingsByStatusAndType()
    {
        var dashboard = new AccountDashboard();
        dashboard.Listings.Add(new AccountListing { Type = "Found", Status = "Active" });
        dashboard.Listings.Add(new AccountListing { Type = "Lost", Status = "Closed" });
        dashboard.Listings.Add(new AccountListing { Type = "Found", Status = "Active" });

        Assert.Equal(2, dashboard.ActiveCount);
        Assert.Equal(1, dashboard.LostCount);
        Assert.Equal(2, dashboard.FoundCount);
    }
}
