namespace LostFound.Data;

public static class PasswordResetRules
{
    public const int MaxAttempts = 5;
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan ResendDelay = TimeSpan.FromSeconds(60);
    public static bool HasValidCode(string? code) =>
        code is { Length: 6 } && code.All(c => c >= '0' && c <= '9');
}

public sealed record PendingPasswordReset(int UserId, string ProtectedCode,
    DateTime ExpiresAtUtc, int Attempts);

public sealed record UserAuthState(bool IsBlocked, bool EmailConfirmed, string Role, int Version);
