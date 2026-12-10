using Microsoft.Data.SqlClient;
using System.Data;

namespace LostFound.Data;

public partial class ListingRepository
{
    private readonly string _connectionString;

    public ListingRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<List<ListingSummary>> GetActiveAsync(
        string? type = null,
        string? search = null,
        int? categoryId = null,
        string? district = null,
        DateTime? dateFrom = null,
        DateTime? dateTo = null)
    {
        if (dateFrom.HasValue && dateTo.HasValue && dateFrom.Value.Date > dateTo.Value.Date)
            throw new ArgumentException("Invalid event date range.", nameof(dateTo));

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
                u.DisplayName AS AuthorName,
                photo.PhotoId AS PreviewPhotoId
            FROM dbo.Listings AS l
            INNER JOIN dbo.Categories AS c
                ON l.CategoryId = c.CategoryId
            INNER JOIN dbo.Locations AS loc
                ON l.LocationId = loc.LocationId
            INNER JOIN dbo.Users AS u
                ON l.AuthorId = u.UserId
            OUTER APPLY (
                SELECT TOP (1) p.PhotoId
                FROM dbo.ListingPhotos AS p
                WHERE p.ListingId = l.ListingId
                ORDER BY p.IsPrimary DESC, p.PhotoId
            ) AS photo
            WHERE l.Status = N'Active'
              AND (@Type IS NULL OR l.Type = @Type)
              AND (@Search IS NULL OR l.Title LIKE N'%' + @Search + N'%')
              AND (@CategoryId IS NULL OR l.CategoryId = @CategoryId)
              AND (@District IS NULL OR loc.District = @District)
              AND (@DateFrom IS NULL OR l.EventDate >= @DateFrom)
              AND (@DateTo IS NULL OR l.EventDate <= @DateTo)
            ORDER BY l.CreatedAt DESC, l.ListingId DESC;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add("@Type", SqlDbType.NVarChar, 10).Value =
            string.IsNullOrWhiteSpace(type) ? DBNull.Value : type;
        command.Parameters.Add("@Search", SqlDbType.NVarChar, 150).Value =
            string.IsNullOrWhiteSpace(search) ? DBNull.Value : search;
        command.Parameters.Add("@CategoryId", SqlDbType.Int).Value =
            categoryId.HasValue ? categoryId.Value : DBNull.Value;
        command.Parameters.Add("@District", SqlDbType.NVarChar, 100).Value =
            string.IsNullOrWhiteSpace(district) ? DBNull.Value : district;

        command.Parameters.Add("@DateFrom", SqlDbType.Date).Value =
            (object?)dateFrom?.Date ?? DBNull.Value;
        command.Parameters.Add("@DateTo", SqlDbType.Date).Value =
            (object?)dateTo?.Date ?? DBNull.Value;

        await using var reader = await command.ExecuteReaderAsync();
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
                AuthorName = reader.GetString(7),
                PreviewPhotoId = reader.IsDBNull(8) ? null : reader.GetInt32(8)
            });
        }

        return listings;
    }

    public async Task<List<string>> GetDistrictsAsync()
    {
        var districts = new List<string>();

        const string sql = """
            SELECT DISTINCT loc.District
            FROM dbo.Locations AS loc
            INNER JOIN dbo.Listings AS l
                ON l.LocationId = loc.LocationId
            WHERE l.Status = N'Active'
              AND loc.District IS NOT NULL
              AND LEN(LTRIM(RTRIM(loc.District))) > 0
            ORDER BY loc.District;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
            districts.Add(reader.GetString(0));

        return districts;
    }
}
