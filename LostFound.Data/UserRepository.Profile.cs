using System.Data;
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

public sealed record UserAvatar(byte[] Bytes, string ContentType);

public partial class UserRepository
{
    public async Task<UserAccount?> GetProfileByIdAsync(int userId)
    {
        if (userId <= 0) return null;
        const string sql = """
            SELECT UserId, DisplayName, Email, PasswordHash, Role, IsBlocked, EmailConfirmed,
                   AuthVersion, CreatedAt, Phone,
                   CAST(CASE WHEN AvatarData IS NULL THEN 0 ELSE 1 END AS bit)
            FROM dbo.Users WHERE UserId = @Id;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = userId;
        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleRow);
        if (!await reader.ReadAsync()) return null;
        return new UserAccount
        {
            UserId = reader.GetInt32(0), DisplayName = reader.GetString(1),
            Email = reader.GetString(2), PasswordHash = reader.GetString(3),
            Role = reader.GetString(4), IsBlocked = reader.GetBoolean(5),
            EmailConfirmed = reader.GetBoolean(6), AuthVersion = reader.GetInt32(7),
            CreatedAt = reader.GetDateTime(8),
            Phone = reader.IsDBNull(9) ? null : reader.GetString(9),
            HasAvatar = reader.GetBoolean(10)
        };
    }

    public async Task<bool> UpdateProfileAsync(int userId, string displayName, string? phone)
    {
        if (userId <= 0 || !ProfileRules.IsValidDisplayName(displayName) ||
            !ProfileRules.TryNormalizePhone(phone, out string? normalizedPhone)) return false;
        const string sql = """
            UPDATE dbo.Users SET DisplayName = @Name, Phone = @Phone
            WHERE UserId = @Id AND IsBlocked = 0 AND EmailConfirmed = 1;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = userId;
        cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 100).Value = displayName.Trim();
        cmd.Parameters.Add("@Phone", SqlDbType.NVarChar, 25).Value = (object?)normalizedPhone ?? DBNull.Value;
        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    public async Task<bool> SaveAvatarAsync(int userId, byte[] bytes, string contentType)
    {
        if (userId <= 0 || ProfileRules.DetectAvatarMime(bytes) != contentType) return false;
        const string sql = """
            UPDATE dbo.Users SET AvatarData = @Data, AvatarContentType = @Type
            WHERE UserId = @Id AND IsBlocked = 0 AND EmailConfirmed = 1;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = userId;
        cmd.Parameters.Add("@Data", SqlDbType.VarBinary, -1).Value = bytes;
        cmd.Parameters.Add("@Type", SqlDbType.NVarChar, 20).Value = contentType;
        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    public async Task<bool> RemoveAvatarAsync(int userId)
    {
        const string sql = """
            UPDATE dbo.Users SET AvatarData = NULL, AvatarContentType = NULL
            WHERE UserId = @Id AND IsBlocked = 0 AND EmailConfirmed = 1;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = userId;
        return await cmd.ExecuteNonQueryAsync() == 1;
    }

    public async Task<UserAvatar?> GetAvatarAsync(int userId)
    {
        if (userId <= 0) return null;
        const string sql = """
            SELECT AvatarData, AvatarContentType FROM dbo.Users
            WHERE UserId = @Id AND IsBlocked = 0 AND EmailConfirmed = 1;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = userId;
        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleRow);
        if (!await reader.ReadAsync() || reader.IsDBNull(0) || reader.IsDBNull(1)) return null;
        string contentType = reader.GetString(1);
        if (contentType is not ("image/png" or "image/jpeg" or "image/webp")) return null;
        return new UserAvatar((byte[])reader[0], contentType);
    }

    /// <summary>Звіряємо попередній хеш, щоби конкурентна зміна пароля не перезаписалася.</summary>
    public async Task<bool> ChangePasswordAsync(int userId, string previousHash, string newHash)
    {
        if (userId <= 0 || string.IsNullOrEmpty(previousHash) || string.IsNullOrEmpty(newHash)) return false;
        const string sql = """
            UPDATE dbo.Users SET PasswordHash = @NewHash, AuthVersion = AuthVersion + 1,
                ResetCodeProtected = NULL, ResetCodeExpiresAt = NULL,
                ResetCodeSentAt = NULL, ResetCodeAttempts = 0
            WHERE UserId = @Id AND PasswordHash = @OldHash AND IsBlocked = 0 AND EmailConfirmed = 1;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync();
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = userId;
        cmd.Parameters.Add("@OldHash", SqlDbType.NVarChar, 500).Value = previousHash;
        cmd.Parameters.Add("@NewHash", SqlDbType.NVarChar, 500).Value = newHash;
        return await cmd.ExecuteNonQueryAsync() == 1;
    }
}
