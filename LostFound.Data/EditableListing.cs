namespace LostFound.Data;

// Дані активного оголошення, яке його автор може змінити.
public sealed class EditableListing
{
    public int ListingId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public int LocationId { get; set; }
    public DateTime EventDate { get; set; }
    public string? PlaceDetails { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
}
