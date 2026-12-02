namespace LostFound.Data;

public class UserAccount
{
    public int UserId { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string Role { get; set; } = "User";

    public bool IsBlocked { get; set; }

    public bool EmailConfirmed { get; set; }

    public DateTime CreatedAt { get; set; }
}
