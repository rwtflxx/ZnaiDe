using System.Data;
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

public partial class UserRepository
{
    public async Task<bool> IssuePasswordResetAsync(string email, string protectedCode)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(protectedCode) || protectedCode.Length > 1024)
            return false;
        const string sql = """
            UPDATE dbo.Users
            SET ResetCodeProtected = @Code,
                ResetCodeExpiresAt = DATEADD(MINUTE, 10, SYSUTCDATETIME()),
                ResetCodeSentAt = SYSUTCDATETIME(), ResetCodeAttempts = 0
            WHERE Email = @Email AND IsBlocked = 0 AND EmailConfirmed = 1
              AND LEN(PasswordHash) > 0
              AND (ResetCodeSentAt IS NULL OR ResetCodeSentAt <= DATEADD(SECOND, -60, SYSUTCDATETIME()));
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@Email", SqlDbType.NVarChar, 255).Value = email.Trim().ToLowerInvariant();
        cmd.Parameters.Add("@Code", SqlDbType.NVarChar, 1024).Value = protectedCode;
        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    public async Task<PendingPasswordReset?> GetPendingPasswordResetAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        const string sql = """
            SELECT UserId, ResetCodeProtected, ResetCodeExpiresAt, ResetCodeAttempts
            FROM dbo.Users
            WHERE Email = @Email AND IsBlocked = 0 AND EmailConfirmed = 1
              AND LEN(PasswordHash) > 0;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@Email", SqlDbType.NVarChar, 255).Value = email.Trim().ToLowerInvariant();
        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleRow);
        if (!await reader.ReadAsync() || reader.IsDBNull(1) || reader.IsDBNull(2)) return null;
        return new(reader.GetInt32(0), reader.GetString(1), reader.GetDateTime(2), reader.GetInt32(3));
    }

    public async Task RegisterPasswordResetFailureAsync(int userId, string protectedCode)
    {
        const string sql = """
            UPDATE dbo.Users SET ResetCodeAttempts = ResetCodeAttempts + 1
            WHERE UserId = @Id AND ResetCodeProtected = @Code
              AND ResetCodeExpiresAt > SYSUTCDATETIME() AND ResetCodeAttempts < 5;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = userId;
        cmd.Parameters.Add("@Code", SqlDbType.NVarChar, 1024).Value = protectedCode;
        await cmd.ExecuteNonQueryAsync();
    }

    // Атомарно використати одноразовий код і відкликати всі попередні cookie-сесії.
    public async Task<bool> CompletePasswordResetAsync(int userId, string protectedCode, string newHash)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(newHash)) return false;
        const string sql = """
            UPDATE dbo.Users
            SET PasswordHash = @Hash,
                AuthVersion = AuthVersion + 1,
                ResetCodeProtected = NULL, ResetCodeExpiresAt = NULL,
                ResetCodeSentAt = NULL, ResetCodeAttempts = 0
            WHERE UserId = @Id AND ResetCodeProtected = @Code
              AND ResetCodeExpiresAt > SYSUTCDATETIME() AND ResetCodeAttempts < 5
              AND IsBlocked = 0 AND EmailConfirmed = 1;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = userId;
        cmd.Parameters.Add("@Code", SqlDbType.NVarChar, 1024).Value = protectedCode;
        cmd.Parameters.Add("@Hash", SqlDbType.NVarChar, 500).Value = newHash;
        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    public async Task<UserAuthState?> GetAuthStateAsync(int userId)
    {
        const string sql = """
            SELECT IsBlocked, EmailConfirmed, Role, AuthVersion
            FROM dbo.Users WHERE UserId = @Id;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = userId;
        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleRow);
        if (!await reader.ReadAsync()) return null;
        return new(reader.GetBoolean(0), reader.GetBoolean(1), reader.GetString(2), reader.GetInt32(3));
    }
}
