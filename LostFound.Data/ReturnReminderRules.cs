namespace LostFound.Data;

public static class ReturnReminderRules
{
    public static readonly TimeSpan FirstReminder = TimeSpan.FromHours(24);
    public static readonly TimeSpan LastReminder = TimeSpan.FromHours(72);
    public static readonly TimeSpan ClaimLease = TimeSpan.FromMinutes(30);

    public static bool IsDue(int stage, DateTime startedUtc, DateTime nowUtc, bool pending) =>
        pending && (stage switch
        {
            0 => nowUtc >= startedUtc && nowUtc < startedUtc.Add(FirstReminder),
            24 => nowUtc >= startedUtc.Add(FirstReminder) && nowUtc < startedUtc.Add(LastReminder),
            72 => nowUtc >= startedUtc.Add(LastReminder),
            _ => false
        });
}

public sealed record ReturnReminderRecipient(int ReturnId, int ApplicationId, string Email,
    string Title);
