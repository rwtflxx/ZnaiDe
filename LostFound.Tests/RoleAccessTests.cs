using LostFound.Data;

namespace LostFound.Tests;

public sealed class RoleAccessTests
{
    [Fact]
    public void AdminStartsInAdminDashboard() =>
        Assert.Equal("/Admin/Index", RoleAccess.DashboardPage(RoleAccess.Administrator));

    [Fact]
    public void RegularUserStartsInUserDashboard() =>
        Assert.Equal("/Account/Index", RoleAccess.DashboardPage(RoleAccess.Member));

    [Fact]
    public void AdminProfileIsSeparate() =>
        Assert.Equal("/Admin/Profile", RoleAccess.ProfilePage(RoleAccess.Administrator));

    [Fact]
    public void RegularUserProfileIsUnchanged() =>
        Assert.Equal("/Account/Index", RoleAccess.ProfilePage(RoleAccess.Member));
}
