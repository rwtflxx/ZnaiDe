namespace LostFound.Data;

public static class EmailCodeRules
{
    public const int CodeLength = 6;
    public const int MaxAttempts = 5;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan ResendDelay = TimeSpan.FromSeconds(60);

    public static bool HasValidFormat(string? value) =>
        value is { Length: CodeLength } && value.All(c => c >= '0' && c <= '9');
}

public sealed class PendingEmailCode
{
    public int UserId { get; init; }
    public string ProtectedCode { get; init; } = "";
    public DateTime ExpiresAtUtc { get; init; }
    public int Attempts { get; init; }
}
