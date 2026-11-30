using Microsoft.Data.SqlClient;
using System.Data;

namespace LostFound.Data;

// Всі зміни обмежені автором, активним статусом та незаблокованим обліковим записом.
public sealed class ListingManageRepository
{
    private readonly string _connectionString;

    public ListingManageRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<EditableListing?> GetForOwnerAsync(int listingId, int authorId)
    {
        if (listingId <= 0 || authorId <= 0) return null;

        const string sql = """
            SELECT l.ListingId, l.Title, l.Description, l.CategoryId, l.LocationId,
                   l.EventDate, l.PlaceDetails, l.Latitude, l.Longitude
            FROM dbo.Listings AS l
            INNER JOIN dbo.Users AS u ON u.UserId = l.AuthorId
            WHERE l.ListingId = @ListingId AND l.AuthorId = @AuthorId
              AND l.Status = N'Active' AND u.IsBlocked = 0;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@ListingId", SqlDbType.Int).Value = listingId;
        command.Parameters.Add("@AuthorId", SqlDbType.Int).Value = authorId;
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow);
        if (!await reader.ReadAsync()) return null;

        return new EditableListing
        {
            ListingId = reader.GetInt32(0),
            Title = reader.GetString(1),
            Description = reader.GetString(2),
            CategoryId = reader.GetInt32(3),
            LocationId = reader.GetInt32(4),
            EventDate = reader.GetDateTime(5),
            PlaceDetails = reader.IsDBNull(6) ? null : reader.GetString(6),
            Latitude = reader.IsDBNull(7) ? null : reader.GetDecimal(7),
            Longitude = reader.IsDBNull(8) ? null : reader.GetDecimal(8)
        };
    }

    public async Task<bool> UpdateAsync(EditableListing item, int authorId)
    {
        if (item.ListingId <= 0 || authorId <= 0) return false;
        if (string.IsNullOrWhiteSpace(item.Title) || string.IsNullOrWhiteSpace(item.Description) ||
            item.Title.Length > 150 || item.Description.Length > 2000 ||
            item.Latitude.HasValue != item.Longitude.HasValue)
            return false;

        const string sql = """
            UPDATE dbo.Listings
            SET Title = @Title, Description = @Description,
                CategoryId = @CategoryId, LocationId = @LocationId,
                EventDate = @EventDate, PlaceDetails = @PlaceDetails,
                Latitude = @Latitude, Longitude = @Longitude,
                UpdatedAt = SYSUTCDATETIME()
            OUTPUT INSERTED.ListingId
            WHERE ListingId = @ListingId AND AuthorId = @AuthorId
              AND Status = N'Active'
              AND EXISTS (SELECT 1 FROM dbo.Users
                          WHERE UserId = @AuthorId AND IsBlocked = 0)
              AND EXISTS (SELECT 1 FROM dbo.Categories
                          WHERE CategoryId = @CategoryId AND IsActive = 1)
              AND EXISTS (SELECT 1 FROM dbo.Locations
                          WHERE LocationId = @LocationId AND IsActive = 1);
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@ListingId", SqlDbType.Int).Value = item.ListingId;
        command.Parameters.Add("@AuthorId", SqlDbType.Int).Value = authorId;
        command.Parameters.Add("@Title", SqlDbType.NVarChar, 150).Value = item.Title.Trim();
        command.Parameters.Add("@Description", SqlDbType.NVarChar, 2000).Value = item.Description.Trim();
        command.Parameters.Add("@CategoryId", SqlDbType.Int).Value = item.CategoryId;
        command.Parameters.Add("@LocationId", SqlDbType.Int).Value = item.LocationId;
        command.Parameters.Add("@EventDate", SqlDbType.Date).Value = item.EventDate.Date;
        command.Parameters.Add("@PlaceDetails", SqlDbType.NVarChar, 250).Value =
            (object?)item.PlaceDetails?.Trim() ?? DBNull.Value;

        var latParameter = command.Parameters.Add("@Latitude", SqlDbType.Decimal);
        latParameter.Precision = 9;
        latParameter.Scale = 6;
        latParameter.Value = (object?)item.Latitude ?? DBNull.Value;
        var lonParameter = command.Parameters.Add("@Longitude", SqlDbType.Decimal);
        lonParameter.Precision = 9;
        lonParameter.Scale = 6;
        lonParameter.Value = (object?)item.Longitude ?? DBNull.Value;

        return await command.ExecuteScalarAsync() is not null;
    }

    // Ручне закриття = Withdrawn. Повернення речі оформлюємо окремою процедурою.
    public async Task<bool> CloseAsync(int listingId, int authorId)
    {
        if (listingId <= 0 || authorId <= 0) return false;

        const string sql = """
            UPDATE dbo.Listings
            SET Status = N'Closed', ClosedReason = N'Withdrawn',
                ClosedAt = SYSUTCDATETIME(), UpdatedAt = SYSUTCDATETIME()
            OUTPUT INSERTED.ListingId
            WHERE ListingId = @ListingId AND AuthorId = @AuthorId
              AND Status = N'Active'
              AND EXISTS (SELECT 1 FROM dbo.Users
                          WHERE UserId = @AuthorId AND IsBlocked = 0);
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@ListingId", SqlDbType.Int).Value = listingId;
        command.Parameters.Add("@AuthorId", SqlDbType.Int).Value = authorId;
        return await command.ExecuteScalarAsync() is not null;
    }
}
