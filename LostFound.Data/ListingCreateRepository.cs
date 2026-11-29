
using Microsoft.Data.SqlClient;
using System.Data;

namespace LostFound.Data;

public partial class ListingCreateRepository
{
    private readonly string _connectionString;

    public ListingCreateRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<int> CreateAsync(NewListing item)
    {
        if (item.Type is not ("Lost" or "Found"))
            throw new ArgumentException("Невідомий тип оголошення.");

        if (string.IsNullOrWhiteSpace(item.Title) ||
            string.IsNullOrWhiteSpace(item.Description))
            throw new ArgumentException("Назва й опис обов'язкові.");

        if (item.Latitude.HasValue != item.Longitude.HasValue)
            throw new ArgumentException(
                "Потрібно вказати обидві координати.");

        const string sql = """
            INSERT INTO dbo.Listings
                (AuthorId, CategoryId, LocationId,
                 Type, Title, Description, PlaceDetails,
                 EventDate, Latitude, Longitude)
            OUTPUT INSERTED.ListingId
            SELECT
                @AuthorId, @CategoryId, @LocationId,
                @Type, @Title, @Description, @PlaceDetails,
                @EventDate, @Latitude, @Longitude
            WHERE EXISTS (
                SELECT 1 FROM dbo.Users
                WHERE UserId = @AuthorId AND IsBlocked = 0
            )
            AND EXISTS (
                SELECT 1 FROM dbo.Categories
                WHERE CategoryId = @CategoryId AND IsActive = 1
            )
            AND EXISTS (
                SELECT 1 FROM dbo.Locations
                WHERE LocationId = @LocationId AND IsActive = 1
            );
            """;

        await using var connection =
            new SqlConnection(_connectionString);

        await connection.OpenAsync();

        await using var command =
            new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@AuthorId", SqlDbType.Int).Value = item.AuthorId;

        command.Parameters.Add(
            "@CategoryId", SqlDbType.Int).Value = item.CategoryId;

        command.Parameters.Add(
            "@LocationId", SqlDbType.Int).Value = item.LocationId;

        command.Parameters.Add(
            "@Type", SqlDbType.NVarChar, 10).Value = item.Type;

        command.Parameters.Add(
            "@Title", SqlDbType.NVarChar, 150
        ).Value = item.Title.Trim();

        command.Parameters.Add(
            "@Description", SqlDbType.NVarChar, 2000
        ).Value = item.Description.Trim();

        command.Parameters.Add(
            "@PlaceDetails", SqlDbType.NVarChar, 250
        ).Value = (object?)item.PlaceDetails ?? DBNull.Value;

        command.Parameters.Add(
            "@EventDate", SqlDbType.Date
        ).Value = item.EventDate.Date;

        var latitude = command.Parameters.Add(
            "@Latitude", SqlDbType.Decimal);
        latitude.Precision = 9;
        latitude.Scale = 6;
        latitude.Value = (object?)item.Latitude ?? DBNull.Value;

        var longitude = command.Parameters.Add(
            "@Longitude", SqlDbType.Decimal);
        longitude.Precision = 9;
        longitude.Scale = 6;
        longitude.Value = (object?)item.Longitude ?? DBNull.Value;

        var result = await command.ExecuteScalarAsync();

        if (result is null || result == DBNull.Value)
            throw new InvalidOperationException(
                "Не вдалося створити оголошення. Перевірте автора, категорію та місце.");

        return Convert.ToInt32(result);
    }
}
