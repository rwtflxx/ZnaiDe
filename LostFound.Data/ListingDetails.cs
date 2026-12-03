namespace LostFound.Data;

public sealed class ListingDetails
{
    public int ListingId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? PlaceDetails { get; set; }
    public DateTime EventDate { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string District { get; set; } = string.Empty;
    public string LocationName { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public int AuthorId { get; set; }
    public string ReportStatus { get; set; } = "None";
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public List<ListingPhotoInfo> Photos { get; } = new();
}

public sealed class ListingPhotoInfo
{
    public int PhotoId { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
}
