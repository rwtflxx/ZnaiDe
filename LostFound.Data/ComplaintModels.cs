namespace LostFound.Data;

public sealed class AdminComplaintOverview
{
    public int PendingCount { get; set; }
    public List<AdminComplaintItem> Items { get; } = new();
}

public sealed class AdminComplaintItem
{
    public int ListingId { get; set; }
    public string Title { get; set; } = "";
    public string ListingStatus { get; set; } = "";
    public string ComplaintStatus { get; set; } = "";
    public string Reason { get; set; } = "";
    public string? Note { get; set; }
    public string AuthorName { get; set; } = "";
    public string ReporterName { get; set; } = "";
    public DateTime ReportedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
}
