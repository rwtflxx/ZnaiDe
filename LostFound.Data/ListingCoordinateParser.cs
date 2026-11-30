using System.Globalization;

namespace LostFound.Data;

public static class ListingCoordinateParser
{
    // HTML/Leaflet передає десяткові координати з крапкою незалежно від мови Windows.
    public static bool TryParse(
        string? latitudeText, string? longitudeText,
        out decimal? latitude, out decimal? longitude)
    {
        latitude = null;
        longitude = null;

        if (string.IsNullOrWhiteSpace(latitudeText) &&
            string.IsNullOrWhiteSpace(longitudeText))
            return true; // Карта необов'язкова.

        const NumberStyles style =
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

        if (!decimal.TryParse(latitudeText, style, CultureInfo.InvariantCulture, out var lat) ||
            !decimal.TryParse(longitudeText, style, CultureInfo.InvariantCulture, out var lon) ||
            lat is < -90m or > 90m || lon is < -180m or > 180m)
            return false;

        latitude = lat;
        longitude = lon;
        return true;
    }
}
