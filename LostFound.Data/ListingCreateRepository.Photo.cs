using System.Data;
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

public partial class ListingCreateRepository
{
    // Stored Procedure створює Listings + ListingPhotos у єдиній SQL-транзакції.
    public async Task<int> CreateWithPhotoAsync(NewListing item,
        string storageKey, string originalFileName, string contentType, long fileSize)
    {
        if (item.Type is not ("Lost" or "Found"))
            throw new ArgumentException("Невідомий тип оголошення.");
        if (string.IsNullOrWhiteSpace(item.Title) || string.IsNullOrWhiteSpace(item.Description))
            throw new ArgumentException("Назва й опис обов'язкові.");
        if (item.Latitude.HasValue != item.Longitude.HasValue)
            throw new ArgumentException("Необхідні обидві координати.");

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand("dbo.usp_CreateListingWithPhoto", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add("@AuthorId", SqlDbType.Int).Value = item.AuthorId;
        command.Parameters.Add("@CategoryId", SqlDbType.Int).Value = item.CategoryId;
        command.Parameters.Add("@LocationId", SqlDbType.Int).Value = item.LocationId;
        command.Parameters.Add("@Type", SqlDbType.NVarChar, 10).Value = item.Type;
        command.Parameters.Add("@Title", SqlDbType.NVarChar, 150).Value = item.Title.Trim();
        command.Parameters.Add("@Description", SqlDbType.NVarChar, 2000).Value = item.Description.Trim();
        command.Parameters.Add("@EventDate", SqlDbType.Date).Value = item.EventDate.Date;
        command.Parameters.Add("@PhotoStorageKey", SqlDbType.NVarChar, 450).Value = storageKey;
        command.Parameters.Add("@PhotoOriginalFileName", SqlDbType.NVarChar, 255).Value = originalFileName;
        command.Parameters.Add("@PhotoContentType", SqlDbType.NVarChar, 50).Value = contentType;
        command.Parameters.Add("@PhotoSizeBytes", SqlDbType.BigInt).Value = fileSize;
        command.Parameters.Add("@PlaceDetails", SqlDbType.NVarChar, 250).Value =
            (object?)item.PlaceDetails ?? DBNull.Value;

        var latitude = command.Parameters.Add("@Latitude", SqlDbType.Decimal);
        latitude.Precision = 9;
        latitude.Scale = 6;
        latitude.Value = (object?)item.Latitude ?? DBNull.Value;
        var longitude = command.Parameters.Add("@Longitude", SqlDbType.Decimal);
        longitude.Precision = 9;
        longitude.Scale = 6;
        longitude.Value = (object?)item.Longitude ?? DBNull.Value;

        var id = command.Parameters.Add("@CreatedListingId", SqlDbType.Int);
        id.Direction = ParameterDirection.Output;

        await command.ExecuteNonQueryAsync();
        return Convert.ToInt32(id.Value);
    }
}
