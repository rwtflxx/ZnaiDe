using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public class ListingPhotoValidationTests
{
    [Fact]
    public async Task CreateWithPhoto_RejectsUnknownListingType()
    {
        var repo = new ListingCreateRepository("unused");
        var item = new NewListing
        {
            Type = "Unknown",
            Title = "Тестова річ",
            Description = "Достатньо довгий тестовий опис."
        };

        await Assert.ThrowsAsync<ArgumentException>(() =>
            repo.CreateWithPhotoAsync(item, "listings/test.jpg", "test.jpg", "image/jpeg", 100));
    }

    [Fact]
    public async Task CreateWithPhoto_RejectsIncompleteCoordinates()
    {
        var repo = new ListingCreateRepository("unused");
        var item = new NewListing
        {
            Type = "Found",
            Title = "Тестова річ",
            Description = "Достатньо довгий тестовий опис.",
            Latitude = 49.553600m,
            Longitude = null
        };

        await Assert.ThrowsAsync<ArgumentException>(() =>
            repo.CreateWithPhotoAsync(item, "listings/test.jpg", "test.jpg", "image/jpeg", 100));
    }
}
