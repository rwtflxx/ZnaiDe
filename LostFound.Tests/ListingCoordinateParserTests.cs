using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public class ListingCoordinateParserTests
{
    [Fact]
    public void EmptyCoordinates_AreAllowed()
    {
        Assert.True(ListingCoordinateParser.TryParse(null, "", out var lat, out var lon));
        Assert.Null(lat);
        Assert.Null(lon);
    }

    [Fact]
    public void ValidCoordinates_AreParsedInvariantly()
    {
        Assert.True(ListingCoordinateParser.TryParse(
            "49.550695", "25.595599", out var lat, out var lon));
        Assert.True(lat.HasValue);
        Assert.True(lon.HasValue);
        Assert.Equal(49.550695m, lat.Value);
        Assert.Equal(25.595599m, lon.Value);
    }

    [Theory]
    [InlineData("49.55", null)]
    [InlineData("91", "25")]
    [InlineData("49,55", "25.59")]
    [InlineData("oops", "25.59")]
    public void InvalidCoordinates_AreRejected(string? latitude, string? longitude)
    {
        Assert.False(ListingCoordinateParser.TryParse(
            latitude, longitude, out var lat, out var lon));
        Assert.Null(lat);
        Assert.Null(lon);
    }
}
