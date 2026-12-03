namespace LostFound.Data;

/// <summary>Централізовані назви ролей і сторінки після входу.</summary>
public static class RoleAccess
{
    public const string Member = "User";
    public const string Administrator = "Admin";

    public static string DashboardPage(string? role) =>
        role == Administrator ? "/Admin/Index" : "/Account/Index";

    public static string ProfilePage(string? role) =>
        role == Administrator ? "/Admin/Profile" : "/Account/Index";
}
