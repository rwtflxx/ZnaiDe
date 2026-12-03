using System.Data;
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

public sealed partial class ChatRepository
{
    private readonly string _connectionString;

    public ChatRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<ChatConversation?> GetForUserAsync(int applicationId, int userId)
    {
        if (applicationId <= 0 || userId <= 0) return null;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        const string accessSql = """
            SELECT a.ApplicationId, l.Title, a.Status, l.Status,
                   CASE WHEN l.AuthorId = @UserId THEN applicant.DisplayName ELSE author.DisplayName END,
                   a.InitialText
            FROM dbo.Applications AS a
            INNER JOIN dbo.Listings AS l ON l.ListingId = a.ListingId
            INNER JOIN dbo.Users AS author ON author.UserId = l.AuthorId
            INNER JOIN dbo.Users AS applicant ON applicant.UserId = a.ApplicantId
            WHERE a.ApplicationId = @ApplicationId
              AND (l.AuthorId = @UserId OR a.ApplicantId = @UserId)
              AND a.Status IN (N'Accepted', N'Completed')
              AND author.IsBlocked = 0 AND applicant.IsBlocked = 0;
            """;

        ChatConversation chat;
        await using (var command = new SqlCommand(accessSql, connection))
        {
            command.Parameters.Add("@ApplicationId", SqlDbType.Int).Value = applicationId;
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow);
            if (!await reader.ReadAsync()) return null;
            chat = new ChatConversation
            {
                ApplicationId = reader.GetInt32(0),
                ListingTitle = reader.GetString(1),
                ApplicationStatus = reader.GetString(2),
                ListingStatus = reader.GetString(3),
                OtherUserName = reader.GetString(4),
                InitialText = reader.GetString(5)
            };
        }

        // Виводимо останні 100 повідомлень, найстаріше з вибірки — першим.
        const string messagesSql = """
            SELECT m.MessageId, m.SenderId, sender.DisplayName, m.Body, m.SentAt,
                   att.AttachmentId, att.OriginalFileName, att.StorageKey, att.ContentType
            FROM (
                SELECT TOP (100) MessageId, ApplicationId, SenderId, Body, SentAt
                FROM dbo.Messages
                WHERE ApplicationId = @ApplicationId
                ORDER BY MessageId DESC
            ) AS m
            INNER JOIN dbo.Users AS sender ON sender.UserId = m.SenderId
            LEFT JOIN dbo.MessageAttachments AS att ON att.MessageId = m.MessageId
            ORDER BY m.MessageId ASC, att.AttachmentId ASC;
            """;

        var byId = new Dictionary<int, ChatMessage>();
        await using (var command = new SqlCommand(messagesSql, connection))
        {
            command.Parameters.Add("@ApplicationId", SqlDbType.Int).Value = applicationId;
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                int messageId = reader.GetInt32(0);
                if (!byId.TryGetValue(messageId, out var message))
                {
                    message = new ChatMessage
                    {
                        MessageId = messageId,
                        SenderId = reader.GetInt32(1),
                        SenderName = reader.GetString(2),
                        Body = reader.IsDBNull(3) ? null : reader.GetString(3),
                        SentAt = reader.GetDateTime(4)
                    };
                    byId.Add(messageId, message);
                    chat.Messages.Add(message);
                }
                if (!reader.IsDBNull(5))
                {
                    message.Attachments.Add(new ChatAttachment
                    {
                        AttachmentId = reader.GetInt32(5),
                        OriginalFileName = reader.GetString(6),
                        StorageKey = reader.GetString(7),
                        ContentType = reader.GetString(8)
                    });
                }
            }
        }
        return chat;
    }

    public async Task SendAsync(int applicationId, int senderId, string? body, NewChatAttachment? image)
    {
        if (applicationId <= 0 || senderId <= 0 || !ChatRules.IsValidMessage(body, image is not null))
            throw new ArgumentException("Некоректне повідомлення чату.");
        if (image is not null && (!ChatRules.IsSafeStorageKey(image.StorageKey) ||
            (image.FileSizeBytes < 1 || image.FileSizeBytes > ChatRules.MaxImageBytes) ||
            image.ContentType is not ("image/jpeg" or "image/png" or "image/webp") ||
            string.IsNullOrWhiteSpace(image.OriginalFileName) || image.OriginalFileName.Length > 255))
            throw new ArgumentException("Некоректне вкладення чату.");

        const string sql = """
            SET XACT_ABORT ON;
            BEGIN TRY
                BEGIN TRANSACTION;
                IF NOT EXISTS (
                    SELECT 1
                    FROM dbo.Applications AS a WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.Listings AS l WITH (UPDLOCK, HOLDLOCK) ON l.ListingId = a.ListingId
                    INNER JOIN dbo.Users AS author ON author.UserId = l.AuthorId
                    INNER JOIN dbo.Users AS applicant ON applicant.UserId = a.ApplicantId
                    WHERE a.ApplicationId = @ApplicationId
                      AND a.Status = N'Accepted' AND l.Status = N'Active'
                      AND (l.AuthorId = @SenderId OR a.ApplicantId = @SenderId)
                      AND author.IsBlocked = 0 AND applicant.IsBlocked = 0
                ) THROW 51060, N'Чат недоступний для надсилання.', 1;

                INSERT dbo.Messages(ApplicationId, SenderId, Body)
                VALUES (@ApplicationId, @SenderId, @Body);
                DECLARE @NewMessageId INT = CONVERT(INT, SCOPE_IDENTITY());

                IF @StorageKey IS NOT NULL
                BEGIN
                    INSERT dbo.MessageAttachments
                        (MessageId, StorageKey, OriginalFileName, ContentType, FileSizeBytes)
                    VALUES (@NewMessageId, @StorageKey, @OriginalFileName, @ContentType, @FileSizeBytes);
                END;
                COMMIT TRANSACTION;
            END TRY
            BEGIN CATCH
                IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
                THROW;
            END CATCH;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@ApplicationId", SqlDbType.Int).Value = applicationId;
        command.Parameters.Add("@SenderId", SqlDbType.Int).Value = senderId;
        command.Parameters.Add("@Body", SqlDbType.NVarChar, 2000).Value =
            (object?)ChatRules.NormalizeBody(body) ?? DBNull.Value;
        command.Parameters.Add("@StorageKey", SqlDbType.NVarChar, 450).Value =
            (object?)image?.StorageKey ?? DBNull.Value;
        command.Parameters.Add("@OriginalFileName", SqlDbType.NVarChar, 255).Value =
            (object?)image?.OriginalFileName ?? DBNull.Value;
        command.Parameters.Add("@ContentType", SqlDbType.NVarChar, 50).Value =
            (object?)image?.ContentType ?? DBNull.Value;
        command.Parameters.Add("@FileSizeBytes", SqlDbType.BigInt).Value =
            (object?)image?.FileSizeBytes ?? DBNull.Value;
        await command.ExecuteNonQueryAsync();
    }

    public async Task<ChatAttachment?> GetAttachmentForUserAsync(int applicationId, int attachmentId, int userId)
    {
        if (applicationId <= 0 || attachmentId <= 0 || userId <= 0) return null;
        const string sql = """
            SELECT att.AttachmentId, att.OriginalFileName, att.StorageKey, att.ContentType
            FROM dbo.MessageAttachments AS att
            INNER JOIN dbo.Messages AS m ON m.MessageId = att.MessageId
            INNER JOIN dbo.Applications AS a ON a.ApplicationId = m.ApplicationId
            INNER JOIN dbo.Listings AS l ON l.ListingId = a.ListingId
            INNER JOIN dbo.Users AS author ON author.UserId = l.AuthorId
            INNER JOIN dbo.Users AS applicant ON applicant.UserId = a.ApplicantId
            WHERE att.AttachmentId = @AttachmentId AND a.ApplicationId = @ApplicationId
              AND (l.AuthorId = @UserId OR a.ApplicantId = @UserId)
              AND a.Status IN (N'Accepted', N'Completed')
              AND author.IsBlocked = 0 AND applicant.IsBlocked = 0;
            """;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@ApplicationId", SqlDbType.Int).Value = applicationId;
        command.Parameters.Add("@AttachmentId", SqlDbType.Int).Value = attachmentId;
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow);
        if (!await reader.ReadAsync()) return null;
        return new ChatAttachment
        {
            AttachmentId = reader.GetInt32(0),
            OriginalFileName = reader.GetString(1),
            StorageKey = reader.GetString(2),
            ContentType = reader.GetString(3)
        };
    }
}
