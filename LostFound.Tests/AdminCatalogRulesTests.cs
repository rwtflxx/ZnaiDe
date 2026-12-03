using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public class AdminCatalogRulesTests
{
    [Theory]
    [InlineData("Центр", "Театральний майдан", true)]
    [InlineData("", "Театральний майдан", false)]
    [InlineData("Центр", " ", false)]
    [InlineData(null, "Майдан", false)]
    public void LocationData_IsValidated(string? district, string? name, bool expected) =>
        Assert.Equal(expected, AdminCatalogRules.ValidLocation(district, name));

    [Fact]
    public void LocationData_RejectsTooLongValues()
    {
        Assert.False(AdminCatalogRules.ValidLocation(new string('A', 101), "Місце"));
        Assert.False(AdminCatalogRules.ValidLocation("Район", new string('A', 151)));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Deactivation_IsForbiddenForActiveReferences(int count, bool expected) =>
        Assert.Equal(expected, AdminCatalogRules.CanDeactivate(count));

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void RenamingLocation_IsForbiddenForHistoricalReferences(int count, bool expected) =>
        Assert.Equal(expected, AdminCatalogRules.CanRenameLocation(count));
}
