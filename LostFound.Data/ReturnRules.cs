namespace LostFound.Data;

public static class ReturnRules
{
    public static bool CanInitiate(bool isAuthor, string applicationStatus,
        string listingStatus, int? returnId) =>
        isAuthor && applicationStatus == "Accepted" && listingStatus == "Active" &&
        returnId is null;

    public static bool CanConfirm(bool isApplicant, string applicationStatus,
        string listingStatus, string? returnStatus) =>
        isApplicant && applicationStatus == "Accepted" && listingStatus == "Active" &&
        returnStatus == "Pending";
}
