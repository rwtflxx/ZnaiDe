using Microsoft.Data.SqlClient;
using System.Data;

namespace LostFound.Data;

public partial class ListingRepository
{
    // Публічні деталі: Hidden/Closed оголошення тут не показуємо.
    public async Task<ListingDetails?> GetDetailsAsync(int listingId)
    {
        if (listingId <= 0) return null;

        const string sql = """
            SELECT l.ListingId, l.Type, l.Title, l.Description,
                   l.PlaceDetails, l.EventDate, l.Latitude, l.Longitude,
                   c.Name AS CategoryName, loc.District,
                   loc.Name AS LocationName, u.DisplayName AS AuthorName,
                   l.AuthorId, l.ReportStatus
            FROM dbo.Listings AS l
            JOIN dbo.Categories AS c ON c.CategoryId = l.CategoryId
            JOIN dbo.Locations AS loc ON loc.LocationId = l.LocationId
            JOIN dbo.Users AS u ON u.UserId = l.AuthorId
            WHERE l.ListingId = @Id AND l.Status = N'Active';
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        ListingDetails? result;

        await using (var command = new SqlCommand(sql, connection))
        {
            command.Parameters.Add("@Id", SqlDbType.Int).Value = listingId;
            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow);
            if (!await reader.ReadAsync()) return null;

            result = new ListingDetails
            {
                ListingId = reader.GetInt32(0),
                Type = reader.GetString(1),
                Title = reader.GetString(2),
                Description = reader.GetString(3),
                PlaceDetails = reader.IsDBNull(4) ? null : reader.GetString(4),
                EventDate = reader.GetDateTime(5),
                Latitude = reader.IsDBNull(6) ? null : (double)reader.GetDecimal(6),
                Longitude = reader.IsDBNull(7) ? null : (double)reader.GetDecimal(7),
                CategoryName = reader.GetString(8),
                District = reader.GetString(9),
                LocationName = reader.GetString(10),
                AuthorName = reader.GetString(11),
                AuthorId = reader.GetInt32(12),
                ReportStatus = reader.GetString(13)
            };
        }

        const string photosSql = """
            SELECT PhotoId, OriginalFileName, StorageKey, ContentType
            FROM dbo.ListingPhotos
            WHERE ListingId = @Id
            ORDER BY IsPrimary DESC, PhotoId;
            """;

        await using (var command = new SqlCommand(photosSql, connection))
        {
            command.Parameters.Add("@Id", SqlDbType.Int).Value = listingId;
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.Photos.Add(new ListingPhotoInfo
                {
                    PhotoId = reader.GetInt32(0),
                    OriginalFileName = reader.GetString(1),
                    StorageKey = reader.GetString(2),
                    ContentType = reader.GetString(3)
                });
            }
        }

        return result;
    }

    // Дозволяємо читати метадані фото лише активного публічного оголошення.
    public async Task<ListingPhotoInfo?> GetPublicPhotoAsync(int listingId, int photoId)
    {
        if (listingId <= 0 || photoId <= 0) return null;

        const string sql = """
            SELECT p.PhotoId, p.OriginalFileName, p.StorageKey, p.ContentType
            FROM dbo.ListingPhotos AS p
            JOIN dbo.Listings AS l ON l.ListingId = p.ListingId
            WHERE p.PhotoId = @PhotoId AND p.ListingId = @ListingId
              AND l.Status = N'Active';
            """;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@ListingId", SqlDbType.Int).Value = listingId;
        command.Parameters.Add("@PhotoId", SqlDbType.Int).Value = photoId;
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow);
        if (!await reader.ReadAsync()) return null;
        return new ListingPhotoInfo
        {
            PhotoId = reader.GetInt32(0),
            OriginalFileName = reader.GetString(1),
            StorageKey = reader.GetString(2),
            ContentType = reader.GetString(3)
        };
    }
}
