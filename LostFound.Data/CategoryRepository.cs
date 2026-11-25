
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

public class CategoryRepository
{
    private readonly string _connectionString;

    public CategoryRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<List<Category>> GetAllAsync()
    {
        var categories = new List<Category>();

        const string sql = """
            SELECT CategoryId, Name
            FROM dbo.Categories
            WHERE IsActive = 1
            ORDER BY Name;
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
            categories.Add(new Category
            {
                CategoryId = reader.GetInt32(0),
                Name = reader.GetString(1)
            });
        }

        return categories;
    }
}
