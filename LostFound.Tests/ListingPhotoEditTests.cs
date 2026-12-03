using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public class ListingPhotoEditTests
{
    [Theory]
    [InlineData("listings/photo.jpg", "photo.jpg")]
    [InlineData("listings/../photo.jpg", null)]
    [InlineData("listings/..\\photo.jpg", null)]
    [InlineData("chat/photo.jpg", null)]
    [InlineData("listings/..", null)]
    public void StorageKey_StaysInsideListingFolder(string key, string? expected) =>
        Assert.Equal(expected, ListingPhotoEdit.TryGetFileName(key));

    [Theory]
    [InlineData(0, "image/jpeg", false)]
    [InlineData(5242881, "image/jpeg", false)]
    [InlineData(5242880, "image/png", true)]
    [InlineData(100, "text/html", false)]
    public void Metadata_ValidatesSizeAndType(long bytes, string mime, bool expected) =>
        Assert.Equal(expected, new ListingPhotoEdit("listings/photo.jpg", "photo.jpg", mime, bytes).IsValid);

    [Fact]
    public async Task Update_RejectsConflictingActionsBeforeConnecting()
    {
        var repo = new ListingManageRepository("unused");
        var result = await repo.UpdateWithPhotoAsync(new EditableListing(), 1,
            new ListingPhotoEdit("listings/photo.jpg", "photo.jpg", "image/jpeg", 100), true);
        Assert.False(result.Saved);
    }
}
