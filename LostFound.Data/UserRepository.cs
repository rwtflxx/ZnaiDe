using Microsoft.Data.SqlClient;
using System.Data;

namespace LostFound.Data;

public partial class UserRepository
{
    private readonly string _connectionString;

    public UserRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<UserAccount?> GetByEmailAsync(string email)
    {
        const string sql = """
            SELECT TOP (1)
                UserId,
                DisplayName,
                Email,
                PasswordHash,
                Role,
                IsBlocked,
                CreatedAt,
                EmailConfirmed,
                AuthVersion
            FROM dbo.Users
            WHERE Email = @Email;
            """;

        await using var connection =
            new SqlConnection(_connectionString);

        await connection.OpenAsync();

        await using var command =
            new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@Email",
            SqlDbType.NVarChar,
            255
        ).Value = email.Trim();

        await using var reader =
            await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new UserAccount
        {
            UserId = reader.GetInt32(0),
            DisplayName = reader.GetString(1),
            Email = reader.GetString(2),
            PasswordHash = reader.GetString(3),
            Role = reader.GetString(4),
            IsBlocked = reader.GetBoolean(5),
            CreatedAt = reader.GetDateTime(6),
            EmailConfirmed = reader.GetBoolean(7),
            AuthVersion = reader.GetInt32(8)
        };
    }
}
