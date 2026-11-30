namespace LostFound.Data;

// Стан повернення в межах конкретної прийнятої заявки.
public sealed class ReturnProgress
{
    public int ApplicationId { get; set; }
    public string ListingType { get; set; } = string.Empty;
    public string ApplicationStatus { get; set; } = string.Empty;
    public string ListingStatus { get; set; } = string.Empty;
    public bool IsAuthor { get; set; }
    public bool IsApplicant { get; set; }
    public int? ReturnId { get; set; }
    public string? Status { get; set; }
    public DateTime? InitiatedAt { get; set; }
    public DateTime? ConfirmedAt { get; set; }

    public bool CanInitiate => ReturnRules.CanInitiate(
        IsAuthor, ApplicationStatus, ListingStatus, ReturnId);
    public bool CanConfirm => ReturnRules.CanConfirm(
        IsApplicant, ApplicationStatus, ListingStatus, Status);
}
