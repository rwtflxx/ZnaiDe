using Microsoft.Data.SqlClient;
using System.Data;

namespace LostFound.Data;

public partial class UserRepository
{
    public async Task<int> CreateAsync(
        string displayName,
        string email,
        string passwordHash)
    {
        const string sql = """
            INSERT INTO dbo.Users
                (DisplayName, Email, PasswordHash, Role, IsBlocked, EmailConfirmed)
            OUTPUT INSERTED.UserId
            VALUES
                (@Name, @Email, @Hash, N'User', 0, 0);
            """;

        await using var connection =
            new SqlConnection(_connectionString);

        await connection.OpenAsync();

        await using var command =
            new SqlCommand(sql, connection);

        command.Parameters.Add(
            "@Name", SqlDbType.NVarChar, 100
        ).Value = displayName.Trim();

        command.Parameters.Add(
            "@Email", SqlDbType.NVarChar, 255
        ).Value = email.Trim();

        command.Parameters.Add(
            "@Hash", SqlDbType.NVarChar, 500
        ).Value = passwordHash;

        var result = await command.ExecuteScalarAsync();

        return Convert.ToInt32(result);
    }
}