
using Microsoft.Data.SqlClient;
using System.Data;

namespace LostFound.Data;

public class ListingRepository
{
    private readonly string _connectionString;

    public ListingRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<List<ListingSummary>> GetActiveAsync(
        string? type = null)
    {
        var listings = new List<ListingSummary>();

        const string sql = """
            SELECT
                l.ListingId,
                l.Type,
                l.Title,
                l.EventDate,
                c.Name AS CategoryName,
                loc.District,
                loc.Name AS LocationName,
                u.DisplayName AS AuthorName
            FROM dbo.Listings AS l
            INNER JOIN dbo.Categories AS c
                ON l.CategoryId = c.CategoryId
            INNER JOIN dbo.Locations AS loc
                ON l.LocationId = loc.LocationId
            INNER JOIN dbo.Users AS u
                ON l.AuthorId = u.UserId
            WHERE l.Status = N'Active'
              AND (@Type IS NULL OR l.Type = @Type)
            ORDER BY l.CreatedAt DESC, l.ListingId DESC;
            """;

        await using var connection =
            new SqlConnection(_connectionString);

        await connection.OpenAsync();

        await using var command =
            new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@Type", SqlDbType.NVarChar, 10
        ).Value = type is null ? DBNull.Value : type;

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            listings.Add(new ListingSummary
            {
                ListingId = reader.GetInt32(0),
                Type = reader.GetString(1),
                Title = reader.GetString(2),
                EventDate = reader.GetDateTime(3),
                CategoryName = reader.GetString(4),
                District = reader.GetString(5),
                LocationName = reader.GetString(6),
                AuthorName = reader.GetString(7)
            });
        }

        return listings;
    }
}
