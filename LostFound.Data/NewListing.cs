
namespace LostFound.Data;

public class NewListing
{
    public int AuthorId { get; set; }

    public int CategoryId { get; set; }

    public int LocationId { get; set; }

    public string Type { get; set; } = "Found";

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string? PlaceDetails { get; set; }

    public DateTime EventDate { get; set; }

    public decimal? Latitude { get; set; }

    public decimal? Longitude { get; set; }
}
