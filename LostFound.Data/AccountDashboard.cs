using System.Linq;

namespace LostFound.Data;

public sealed class AccountDashboard
{
    public UserAccount User { get; set; } = new();
    public List<AccountListing> Listings { get; } = new();

    public int ActiveCount => Listings.Count(x => x.Status == "Active");
    public int FoundCount => Listings.Count(x => x.Type == "Found");
    public int LostCount => Listings.Count(x => x.Type == "Lost");
}

public sealed class AccountListing
{
    public int ListingId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string District { get; set; } = string.Empty;
    public string LocationName { get; set; } = string.Empty;
    public DateTime EventDate { get; set; }
}
