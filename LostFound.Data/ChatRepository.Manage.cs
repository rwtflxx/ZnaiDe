using System.Data;
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

public sealed partial class ChatRepository
{
    // Блокування заявки та оголошення утримуються до завершення транзакції.
    private const string OwnActiveMessage = """
        SELECT m.MessageId FROM dbo.Messages AS m WITH (UPDLOCK, HOLDLOCK)
        JOIN dbo.Applications AS a WITH (UPDLOCK, HOLDLOCK) ON a.ApplicationId = m.ApplicationId
        JOIN dbo.Listings AS l WITH (UPDLOCK, HOLDLOCK) ON l.ListingId = a.ListingId
        JOIN dbo.Users AS author WITH (HOLDLOCK) ON author.UserId = l.AuthorId
        JOIN dbo.Users AS applicant WITH (HOLDLOCK) ON applicant.UserId = a.ApplicantId
        WHERE m.MessageId = @MessageId AND m.ApplicationId = @ApplicationId
          AND m.SenderId = @UserId AND (l.AuthorId = @UserId OR a.ApplicantId = @UserId)
          AND a.Status = N'Accepted' AND l.Status = N'Active'
          AND author.IsBlocked = 0 AND applicant.IsBlocked = 0
          AND ((l.AuthorId = @UserId AND author.Role = N'User')
            OR (a.ApplicantId = @UserId AND applicant.Role = N'User'));
        """;

    private static void AddMessageParameters(SqlCommand command, int applicationId, int messageId, int userId)
    {
        command.Parameters.Add("@ApplicationId", SqlDbType.Int).Value = applicationId;
        command.Parameters.Add("@MessageId", SqlDbType.Int).Value = messageId;
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
    }

    public async Task<bool> EditMessageAsync(int applicationId, int messageId, int userId, string? body)
    {
        if (applicationId <= 0 || messageId <= 0 || userId <= 0 || !ChatRules.IsValidMessage(body, false)) return false;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        await using var access = new SqlCommand(OwnActiveMessage, connection, transaction);
        AddMessageParameters(access, applicationId, messageId, userId);
        if (await access.ExecuteScalarAsync() is null) { await transaction.RollbackAsync(); return false; }
        await using var command = new SqlCommand("UPDATE dbo.Messages SET Body = @Body WHERE MessageId = @MessageId; SELECT CAST(@@ROWCOUNT AS INT);", connection, transaction);
        command.Parameters.Add("@MessageId", SqlDbType.Int).Value = messageId;
        command.Parameters.Add("@Body", SqlDbType.NVarChar, 2000).Value = ChatRules.NormalizeBody(body)!;
        bool changed = (int)(await command.ExecuteScalarAsync() ?? 0) == 1;
        await transaction.CommitAsync();
        return changed;
    }

    // null = відмовлено; порожній список = видалено текстове повідомлення.
    public async Task<IReadOnlyList<string>?> DeleteMessageAsync(int applicationId, int messageId, int userId)
    {
        if (applicationId <= 0 || messageId <= 0 || userId <= 0) return null;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        await using var access = new SqlCommand(OwnActiveMessage, connection, transaction);
        AddMessageParameters(access, applicationId, messageId, userId);
        if (await access.ExecuteScalarAsync() is null) { await transaction.RollbackAsync(); return null; }
        var keys = new List<string>();
        await using (var attachments = new SqlCommand("DELETE dbo.MessageAttachments OUTPUT DELETED.StorageKey WHERE MessageId = @MessageId;", connection, transaction))
        {
            attachments.Parameters.Add("@MessageId", SqlDbType.Int).Value = messageId;
            await using var reader = await attachments.ExecuteReaderAsync();
            while (await reader.ReadAsync()) keys.Add(reader.GetString(0));
        }
        await using var command = new SqlCommand("DELETE dbo.Messages WHERE MessageId = @MessageId; SELECT CAST(@@ROWCOUNT AS INT);", connection, transaction);
        command.Parameters.Add("@MessageId", SqlDbType.Int).Value = messageId;
        if ((int)(await command.ExecuteScalarAsync() ?? 0) != 1) { await transaction.RollbackAsync(); return null; }
        await transaction.CommitAsync();
        return keys;
    }
}
