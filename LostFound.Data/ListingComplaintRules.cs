namespace LostFound.Data;

// За домовленістю: одна скарга на оголошення, без окремої таблиці.
// Значення причин зберігаємо стабільними кодами, а показуємо українською.
public static class ListingComplaintRules
{
    public static bool IsValidReason(string? reason) =>
        reason is "Spam" or "Fraud" or "Abuse" or "Other";

    public static bool IsValidNote(string? note) => note is null || note.Length <= 500;

    public static bool CanSubmit(int reporterId, int authorId, string? role,
        string? listingStatus, string? complaintStatus) =>
        reporterId > 0 && authorId > 0 && reporterId != authorId &&
        role == "User" && listingStatus == "Active" && complaintStatus == "None";

    public static bool IsValidDecision(string? decision) => decision is "Dismiss" or "Hide";

    public static string ReasonLabel(string reason) => reason switch
    {
        "Spam" => "Спам або реклама",
        "Fraud" => "Підозра на шахрайство",
        "Abuse" => "Образливий або неприйнятний вміст",
        "Other" => "Інша причина",
        _ => "Невідома причина"
    };
}
