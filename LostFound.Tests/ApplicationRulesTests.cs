using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public class ApplicationRulesTests
{
    [Fact]
    public void ValidMessage_IsAccepted()
    {
        Assert.True(ApplicationRules.IsValidMessage("Я знайшов ваш загублений рюкзак."));
    }

    [Fact]
    public void EmptyMessage_IsRejected()
    {
        Assert.False(ApplicationRules.IsValidMessage("   "));
    }

    [Fact]
    public void MessageOver1000Characters_IsRejected()
    {
        Assert.False(ApplicationRules.IsValidMessage(new string('a', 1001)));
    }

    [Theory]
    [InlineData("Accepted")]
    [InlineData("Rejected")]
    public void AllowedDecision_IsRecognized(string decision)
    {
        Assert.True(ApplicationRules.IsDecision(decision));
    }

    [Theory]
    [InlineData("Pending")]
    [InlineData("Completed")]
    [InlineData("Anything")]
    public void OtherDecision_IsRejected(string decision)
    {
        Assert.False(ApplicationRules.IsDecision(decision));
    }
    [Theory]
    [InlineData("Pending", "Active", true)]
    [InlineData("Pending", "Closed", false)]
    [InlineData("Pending", "Hidden", false)]
    [InlineData("Accepted", "Active", false)]
    [InlineData("Rejected", "Active", false)]
    [InlineData("Cancelled", "Active", false)]
    [InlineData("Completed", "Active", false)]
    public void Cancel_IsOnlyAvailableWhilePendingAndListingActive(
        string applicationStatus, string listingStatus, bool expected)
    {
        Assert.Equal(expected, ApplicationRules.CanCancel(applicationStatus, listingStatus));
    }

    [Fact]
    public void CancelledApplication_RendersReadableStatus()
    {
        Assert.Equal("Скасована", ApplicationRules.StatusLabel("Cancelled"));
    }

}
