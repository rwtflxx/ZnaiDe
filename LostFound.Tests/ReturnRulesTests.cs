using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public sealed class ReturnRulesTests
{
    [Theory]
    [InlineData(true, "Accepted", "Active", null, true)]
    [InlineData(false, "Accepted", "Active", null, false)]
    [InlineData(true, "Pending", "Active", null, false)]
    [InlineData(true, "Accepted", "Closed", null, false)]
    [InlineData(true, "Accepted", "Active", 4, false)]
    public void OnlyAuthorCanInitiateAcceptedReturn(bool author, string application,
        string listing, int? existingReturnId, bool expected)
    {
        Assert.Equal(expected, ReturnRules.CanInitiate(author, application, listing, existingReturnId));
    }

    [Theory]
    [InlineData(true, "Accepted", "Active", "Pending", true)]
    [InlineData(false, "Accepted", "Active", "Pending", false)]
    [InlineData(true, "Pending", "Active", "Pending", false)]
    [InlineData(true, "Accepted", "Closed", "Pending", false)]
    [InlineData(true, "Accepted", "Active", "Confirmed", false)]
    [InlineData(true, "Accepted", "Active", null, false)]
    public void OnlyApplicantCanConfirmPendingReturn(bool applicant, string application,
        string listing, string? returnStatus, bool expected)
    {
        Assert.Equal(expected, ReturnRules.CanConfirm(applicant, application, listing, returnStatus));
    }
}
