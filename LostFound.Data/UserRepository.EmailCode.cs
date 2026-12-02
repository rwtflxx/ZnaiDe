using System.Data;
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

public partial class UserRepository
{
    // SQL сам обмежує повторне надсилання, навіть якщо запити прийшли одночасно.
    public async Task<bool> IssueEmailCodeAsync(int userId, string protectedCode)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(protectedCode) || protectedCode.Length > 1024)
            return false;
        const string sql = """
            UPDATE dbo.Users
            SET EmailCodeProtected = @Token,
                EmailCodeExpiresAt = DATEADD(MINUTE, 10, SYSUTCDATETIME()),
                EmailCodeSentAt = SYSUTCDATETIME(),
                EmailCodeAttempts = 0
            WHERE UserId = @UserId AND IsBlocked = 0 AND EmailConfirmed = 0
              AND (EmailCodeSentAt IS NULL OR EmailCodeSentAt <= DATEADD(SECOND, -60, SYSUTCDATETIME()));
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        cmd.Parameters.Add("@Token", SqlDbType.NVarChar, 1024).Value = protectedCode;
        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    public async Task<PendingEmailCode?> GetPendingEmailCodeAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        const string sql = """
            SELECT UserId, EmailCodeProtected, EmailCodeExpiresAt, EmailCodeAttempts
            FROM dbo.Users
            WHERE Email = @Email AND IsBlocked = 0 AND EmailConfirmed = 0;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@Email", SqlDbType.NVarChar, 255).Value = email.Trim();
        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleRow);
        if (!await reader.ReadAsync() || reader.IsDBNull(1) || reader.IsDBNull(2)) return null;
        return new PendingEmailCode
        {
            UserId = reader.GetInt32(0),
            ProtectedCode = reader.GetString(1),
            ExpiresAtUtc = reader.GetDateTime(2),
            Attempts = reader.GetInt32(3)
        };
    }

    public async Task<bool> ConfirmEmailCodeAsync(int userId, string currentProtectedCode)
    {
        const string sql = """
            UPDATE dbo.Users
            SET EmailConfirmed = 1, EmailCodeProtected = NULL,
                EmailCodeExpiresAt = NULL, EmailCodeAttempts = 0
            WHERE UserId = @UserId AND EmailConfirmed = 0 AND IsBlocked = 0
              AND EmailCodeProtected = @Token
              AND EmailCodeExpiresAt > SYSUTCDATETIME()
              AND EmailCodeAttempts < 5;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        cmd.Parameters.Add("@Token", SqlDbType.NVarChar, 1024).Value = currentProtectedCode;
        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    public async Task RegisterEmailCodeFailureAsync(int userId, string currentProtectedCode)
    {
        const string sql = """
            UPDATE dbo.Users SET EmailCodeAttempts = EmailCodeAttempts + 1
            WHERE UserId = @UserId AND EmailConfirmed = 0 AND IsBlocked = 0
              AND EmailCodeProtected = @Token
              AND EmailCodeExpiresAt > SYSUTCDATETIME()
              AND EmailCodeAttempts < 5;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        cmd.Parameters.Add("@Token", SqlDbType.NVarChar, 1024).Value = currentProtectedCode;
        await cmd.ExecuteNonQueryAsync();
    }
}
