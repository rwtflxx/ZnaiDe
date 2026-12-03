namespace LostFound.Data;

public sealed class ApplicationListing
{
    public int ListingId { get; set; }
    public int AuthorId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
}

public sealed class ApplicationRecord
{
    public int ApplicationId { get; set; }
    public int ListingId { get; set; }
    public string ListingTitle { get; set; } = string.Empty;
    public string ListingType { get; set; } = string.Empty;
    public string InitialText { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string ListingStatus { get; set; } = string.Empty;
    public string OtherUserName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool CanDecide => Status == "Pending" && ListingStatus == "Active";
    public bool CanCancel => ApplicationRules.CanCancel(Status, ListingStatus);
}

public sealed class ApplicationInbox
{
    public List<ApplicationRecord> Incoming { get; } = new();
    public List<ApplicationRecord> Outgoing { get; } = new();
}

public static class ApplicationRules
{
    public static bool IsValidMessage(string? message) =>
        !string.IsNullOrWhiteSpace(message) &&
        message.Trim().Length <= 1000;

    public static bool IsDecision(string? decision) =>
        decision is "Accepted" or "Rejected";

    // Заявник може відкликати лише заявку, яку автор ще не розглянув.
    public static bool CanCancel(string? applicationStatus, string? listingStatus) =>
        applicationStatus == "Pending" && listingStatus == "Active";

    public static string StatusLabel(string status) => status switch
    {
        "Pending" => "Очікує рішення",
        "Accepted" => "Прийнята",
        "Rejected" => "Відхилена",
        "Cancelled" => "Скасована",
        "Completed" => "Завершена",
        _ => status
    };
}
