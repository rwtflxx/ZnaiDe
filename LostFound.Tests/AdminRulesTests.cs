using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public class AdminRulesTests
{
    [Theory]
    [InlineData(1, 2, "User", true)]
    [InlineData(1, 1, "User", false)]
    [InlineData(1, 2, "Admin", false)]
    [InlineData(0, 2, "User", false)]
    public void BlockingRule_Works(int actor, int target, string role, bool expected) =>
        Assert.Equal(expected, AdminRules.CanBlockUser(actor, target, role));

    [Theory]
    [InlineData("Гаманці та сумки", true)]
    [InlineData(" ", false)]
    [InlineData(null, false)]
    public void CategoryName_Validation(string? name, bool expected) =>
        Assert.Equal(expected, AdminRules.IsValidCategoryName(name));

    [Fact]
    public void CategoryName_RejectsTooLongValue() =>
        Assert.False(AdminRules.IsValidCategoryName(new string('a', 101)));

    [Theory]
    [InlineData("Active", true, true)]
    [InlineData("Hidden", false, true)]
    [InlineData("Closed", false, false)]
    [InlineData("Closed", true, false)]
    [InlineData("Active", false, false)]
    public void Moderation_OnlyChangesActiveOrHidden(string status, bool hide, bool expected) =>
        Assert.Equal(expected, AdminRules.CanModerateListing(status, hide));
}
