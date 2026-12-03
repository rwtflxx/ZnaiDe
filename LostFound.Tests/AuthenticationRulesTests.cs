using LostFound.Data;

namespace LostFound.Tests;

public class AuthenticationRulesTests
{
    private static UserAuthState Active(int version = 1, string role = "User") =>
        new(false, true, role, version);

    [Fact] public void BlockedUserRejected() =>
        Assert.False(AuthenticationRules.IsCookieValid(new(true, true, "User", 1), "User", "1"));
    [Fact] public void EmailUnconfirmedRejected() =>
        Assert.False(AuthenticationRules.IsCookieValid(new(false, false, "User", 1), "User", "1"));
    [Fact] public void OldCookieRejectedAfterPasswordReset() =>
        Assert.False(AuthenticationRules.IsCookieValid(Active(2), "User", "1"));
    [Fact] public void ElevatedRoleDoesNotPassWithOldRole() =>
        Assert.False(AuthenticationRules.IsCookieValid(Active(1, "Admin"), "User", "1"));
    [Fact] public void NewlyIssuedCookieAccepted() =>
        Assert.True(AuthenticationRules.IsCookieValid(Active(3), "User", "3"));
    [Fact] public void LegacyCookieAcceptedOnlyBeforePasswordReset()
    {
        Assert.True(AuthenticationRules.IsCookieValid(Active(1), "User", null));
        Assert.False(AuthenticationRules.IsCookieValid(Active(2), "User", null));
    }
}
