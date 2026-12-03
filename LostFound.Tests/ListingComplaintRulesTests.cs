using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public sealed class ListingComplaintRulesTests
{
    [Theory]
    [InlineData("Spam", true)]
    [InlineData("Fraud", true)]
    [InlineData("Abuse", true)]
    [InlineData("Other", true)]
    [InlineData("spam", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Reasons_AreWhitelisted(string? reason, bool expected) =>
        Assert.Equal(expected, ListingComplaintRules.IsValidReason(reason));

    [Fact]
    public void Comment_Max500Characters() {
        Assert.True(ListingComplaintRules.IsValidNote(null));
        Assert.True(ListingComplaintRules.IsValidNote(new string('a', 500)));
        Assert.False(ListingComplaintRules.IsValidNote(new string('a', 501)));
    }

    [Theory]
    [InlineData(3, 4, "User", "Active", "None", true)]
    [InlineData(4, 4, "User", "Active", "None", false)]
    [InlineData(3, 4, "Admin", "Active", "None", false)]
    [InlineData(3, 4, "User", "Closed", "None", false)]
    [InlineData(3, 4, "User", "Active", "Pending", false)]
    [InlineData(3, 4, "User", "Active", "Dismissed", false)]
    [InlineData(0, 4, "User", "Active", "None", false)]
    public void Report_PermissionsAreChecked(int reporter, int author, string role,
        string status, string report, bool expected) =>
        Assert.Equal(expected, ListingComplaintRules.CanSubmit(reporter, author, role, status, report));

    [Theory]
    [InlineData("Hide", true)]
    [InlineData("Dismiss", true)]
    [InlineData("Delete", false)]
    [InlineData("", false)]
    public void Moderation_DecisionsAreWhitelisted(string decision, bool expected) =>
        Assert.Equal(expected, ListingComplaintRules.IsValidDecision(decision));
}
