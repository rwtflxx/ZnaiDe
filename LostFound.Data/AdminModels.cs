namespace LostFound.Data;

public sealed class AdminDashboard
{
    public List<AdminUserItem> Users { get; } = new();
    public List<AdminCategoryItem> Categories { get; } = new();
    public List<AdminLocationItem> Locations { get; } = new();
    public List<AdminListingItem> Listings { get; } = new();
    public int TotalUsers { get; set; }
    public int ActiveListings { get; set; }
    public int HiddenListings { get; set; }
    public int PendingApplications { get; set; }
    public int PendingComplaints { get; set; }
}

public sealed class AdminUserItem
{
    public int UserId { get; set; }
    public string DisplayName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public bool IsBlocked { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class AdminCategoryItem
{
    public int CategoryId { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
    public int ActiveListingCount { get; set; }
}

public sealed class AdminListingItem
{
    public int ListingId { get; set; }
    public string Title { get; set; } = "";
    public string Type { get; set; } = "";
    public string Status { get; set; } = "";
    public string AuthorName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public sealed class AdminLocationItem
{
    public int LocationId { get; set; }
    public string District { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
    public int ActiveListingCount { get; set; }
    public int TotalListingCount { get; set; }
}
