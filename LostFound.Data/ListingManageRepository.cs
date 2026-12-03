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

    public async Task<bool> UpdateAsync(EditableListing item, int authorId) =>
        (await UpdateWithPhotoAsync(item, authorId, null, false)).Saved;

    public async Task<ListingEditResult> UpdateWithPhotoAsync(EditableListing item,
        int authorId, ListingPhotoEdit? photo, bool removePhoto)
    {
        if ((photo is not null && removePhoto) || (photo is not null && !photo.IsValid))
            return new(false, Array.Empty<string>());
        if (item.ListingId <= 0 || authorId <= 0) return new(false, Array.Empty<string>());
        if (string.IsNullOrWhiteSpace(item.Title) || string.IsNullOrWhiteSpace(item.Description) ||
            item.Title.Length > 150 || item.Description.Length > 2000 ||
            item.Latitude.HasValue != item.Longitude.HasValue)
            return new(false, Array.Empty<string>());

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
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        await using var command = new SqlCommand(sql, connection, transaction);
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

        if (await command.ExecuteScalarAsync() is null)
        {
            await transaction.RollbackAsync();
            return new(false, Array.Empty<string>());
        }

        var removed = new List<string>();
        if (photo is not null || removePhoto)
        {
            // Редактор керує одним основним фото; інші вкладення не зачіпаємо.
            const string photoSql = """
                DECLARE @PhotoId int = (SELECT TOP (1) PhotoId FROM dbo.ListingPhotos
                    WHERE ListingId = @ListingId ORDER BY IsPrimary DESC, PhotoId);
                IF @Remove = 1
                    DELETE dbo.ListingPhotos OUTPUT DELETED.StorageKey WHERE PhotoId = @PhotoId;
                ELSE IF @PhotoId IS NOT NULL
                    UPDATE dbo.ListingPhotos SET StorageKey = @Key, OriginalFileName = @Name,
                        ContentType = @Mime, FileSizeBytes = @Size, IsPrimary = 1,
                        UploadedAt = SYSUTCDATETIME()
                    OUTPUT DELETED.StorageKey WHERE PhotoId = @PhotoId;
                ELSE
                    INSERT dbo.ListingPhotos (ListingId, StorageKey, OriginalFileName,
                        ContentType, FileSizeBytes, IsPrimary)
                    VALUES (@ListingId, @Key, @Name, @Mime, @Size, 1);
                """;
            await using var photoCommand = new SqlCommand(photoSql, connection, transaction);
            photoCommand.Parameters.Add("@ListingId", SqlDbType.Int).Value = item.ListingId;
            photoCommand.Parameters.Add("@Remove", SqlDbType.Bit).Value = removePhoto;
            photoCommand.Parameters.Add("@Key", SqlDbType.NVarChar, 450).Value = (object?)photo?.StorageKey ?? DBNull.Value;
            photoCommand.Parameters.Add("@Name", SqlDbType.NVarChar, 255).Value = (object?)photo?.OriginalFileName ?? DBNull.Value;
            photoCommand.Parameters.Add("@Mime", SqlDbType.NVarChar, 50).Value = (object?)photo?.ContentType ?? DBNull.Value;
            photoCommand.Parameters.Add("@Size", SqlDbType.BigInt).Value = (object?)photo?.FileSizeBytes ?? DBNull.Value;
            await using var reader = await photoCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync()) removed.Add(reader.GetString(0));
        }
        await transaction.CommitAsync();
        return new(true, removed);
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
