using Microsoft.Data.SqlClient;

namespace LostFound.Data;

public class LocationRepository
{
    private readonly string _connectionString;

    public LocationRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<List<LocationOption>> GetAllAsync()
    {
        var locations = new List<LocationOption>();

        const string sql = """
            SELECT LocationId, Name, District
            FROM dbo.Locations
            WHERE IsActive = 1
            ORDER BY District, Name;
            """;

        await using var connection =
            new SqlConnection(_connectionString);

        await connection.OpenAsync();

        await using var command =
            new SqlCommand(sql, connection);

        await using var reader =
            await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            locations.Add(new LocationOption
            {
                LocationId = reader.GetInt32(0),
                Name = reader.GetString(1),
                District = reader.IsDBNull(2)
                    ? string.Empty
                    : reader.GetString(2)
            });
        }

        return locations;
    }
}