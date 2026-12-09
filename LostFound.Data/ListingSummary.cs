
namespace LostFound.Data;

public class ListingSummary
{
    public int ListingId { get; set; }

    public int? PreviewPhotoId { get; set; }

    public string Type { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public DateTime EventDate { get; set; }

    public string CategoryName { get; set; } = string.Empty;

    public string District { get; set; } = string.Empty;

    public string LocationName { get; set; } = string.Empty;

    public string AuthorName { get; set; } = string.Empty;
}
