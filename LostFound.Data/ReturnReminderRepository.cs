using System.Data;
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

// Атомарне резервування задачі, щоб паралельні воркери не слали дублікати.
public sealed class ReturnReminderRepository
{
    private readonly string _connectionString;
    public ReturnReminderRepository(string connectionString) => _connectionString = connectionString;

    private static (string claimed, string sent, string period) Columns(int stage) => stage switch
    {
        0 => ("NoticeClaimedAt", "NoticeSentAt", "r.InitiatedAt > DATEADD(HOUR, -24, SYSUTCDATETIME())"),
        24 => ("Reminder24ClaimedAt", "Reminder24SentAt", "r.InitiatedAt <= DATEADD(HOUR, -24, SYSUTCDATETIME()) AND r.InitiatedAt > DATEADD(HOUR, -72, SYSUTCDATETIME())"),
        72 => ("Reminder72ClaimedAt", "Reminder72SentAt", "r.InitiatedAt <= DATEADD(HOUR, -72, SYSUTCDATETIME())"),
        _ => throw new ArgumentOutOfRangeException(nameof(stage))
    };

    public async Task<int?> ClaimNextAsync(int stage, CancellationToken token)
    {
        var (claimed, sent, period) = Columns(stage); // Лише заздалегідь перевірені назви колонок.
        string sql = $"""
            ;WITH Due AS (
                SELECT TOP (1) r.ReturnId, r.{claimed}
                FROM dbo.[Returns] AS r WITH (UPDLOCK, READPAST, ROWLOCK)
                JOIN dbo.Applications AS a ON a.ApplicationId = r.ApplicationId
                JOIN dbo.Listings AS l ON l.ListingId = r.ListingId
                JOIN dbo.Users AS receiver ON receiver.UserId = a.ApplicantId
                WHERE r.Status = N'Pending' AND a.Status = N'Accepted'
                  AND l.Status = N'Active' AND receiver.IsBlocked = 0 AND receiver.EmailConfirmed = 1
                  AND r.{sent} IS NULL
                  AND (r.{claimed} IS NULL OR r.{claimed} <= DATEADD(MINUTE, -30, SYSUTCDATETIME()))
                  AND {period}
                ORDER BY r.InitiatedAt, r.ReturnId
            )
            UPDATE Due SET {claimed} = SYSUTCDATETIME()
            OUTPUT inserted.ReturnId;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync(token);
        await using var cmd = new SqlCommand(sql, con);
        object? result = await cmd.ExecuteScalarAsync(token);
        return result is null or DBNull ? null : Convert.ToInt32(result);
    }

    public async Task<ReturnReminderRecipient?> GetRecipientAsync(int returnId, CancellationToken token)
    {
        const string sql = """
            SELECT r.ReturnId, r.ApplicationId, u.Email, l.Title
            FROM dbo.[Returns] AS r
            JOIN dbo.Applications AS a ON a.ApplicationId = r.ApplicationId
            JOIN dbo.Listings AS l ON l.ListingId = r.ListingId
            JOIN dbo.Users AS u ON u.UserId = a.ApplicantId
            WHERE r.ReturnId = @Id AND r.Status = N'Pending'
              AND a.Status = N'Accepted' AND l.Status = N'Active'
              AND u.IsBlocked = 0 AND u.EmailConfirmed = 1;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync(token);
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = returnId;
        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleRow, token);
        return await reader.ReadAsync(token)
            ? new(reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2), reader.GetString(3))
            : null;
    }

    public async Task MarkSentAsync(int returnId, int stage, CancellationToken token)
    {
        var (claimed, sent, _) = Columns(stage);
        string sql = $"""
            UPDATE dbo.[Returns]
            SET {sent} = SYSUTCDATETIME(), {claimed} = NULL
            WHERE ReturnId = @Id AND Status = N'Pending' AND {sent} IS NULL AND {claimed} IS NOT NULL;
            """;
        await using var con = new SqlConnection(_connectionString);
        await con.OpenAsync(token);
        await using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = returnId;
        await cmd.ExecuteNonQueryAsync(token);
    }
}
