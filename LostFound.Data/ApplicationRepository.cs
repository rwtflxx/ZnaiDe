using System.Data;
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

public sealed class ApplicationRepository
{
    private readonly string _connectionString;

    public ApplicationRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<ApplicationListing?> GetListingForApplicationAsync(int listingId)
    {
        if (listingId <= 0) return null;

        const string sql = """
            SELECT ListingId, AuthorId, Title, Type
            FROM dbo.Listings
            WHERE ListingId = @ListingId AND Status = N'Active';
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@ListingId", SqlDbType.Int).Value = listingId;
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow);

        if (!await reader.ReadAsync()) return null;
        return new ApplicationListing
        {
            ListingId = reader.GetInt32(0),
            AuthorId = reader.GetInt32(1),
            Title = reader.GetString(2),
            Type = reader.GetString(3)
        };
    }

    public async Task<int> SubmitAsync(int listingId, int applicantId, string message)
    {
        if (listingId <= 0 || applicantId <= 0 || !ApplicationRules.IsValidMessage(message))
            throw new ArgumentException("Некоректні дані заявки.");

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand("dbo.usp_SubmitApplication", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add("@ListingId", SqlDbType.Int).Value = listingId;
        command.Parameters.Add("@ApplicantId", SqlDbType.Int).Value = applicantId;
        command.Parameters.Add("@InitialText", SqlDbType.NVarChar, 1000).Value = message.Trim();
        var newId = command.Parameters.Add("@CreatedApplicationId", SqlDbType.Int);
        newId.Direction = ParameterDirection.Output;

        await command.ExecuteNonQueryAsync();
        return Convert.ToInt32(newId.Value);
    }

    public async Task DecideAsync(int applicationId, int actorUserId, string decision)
    {
        if (applicationId <= 0 || actorUserId <= 0 || !ApplicationRules.IsDecision(decision))
            throw new ArgumentException("Некоректне рішення щодо заявки.");

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        // Заблокований користувач не може ухвалювати рішення.
        const string blockedSql = "SELECT IsBlocked FROM dbo.Users WHERE UserId = @UserId;";
        await using (var check = new SqlCommand(blockedSql, connection))
        {
            check.Parameters.Add("@UserId", SqlDbType.Int).Value = actorUserId;
            var blocked = await check.ExecuteScalarAsync();
            if (blocked is not bool isBlocked || isBlocked)
                throw new InvalidOperationException("Обліковий запис недоступний.");
        }

        await using var command = new SqlCommand("dbo.usp_DecideApplication", connection)
        {
            CommandType = CommandType.StoredProcedure
        };
        command.Parameters.Add("@ApplicationId", SqlDbType.Int).Value = applicationId;
        command.Parameters.Add("@ActorUserId", SqlDbType.Int).Value = actorUserId;
        command.Parameters.Add("@Decision", SqlDbType.NVarChar, 16).Value = decision;
        await command.ExecuteNonQueryAsync();
    }

    // Логічне видалення: зберігаємо запис і всю історію, але вимикаємо заявку.
    // Усі перевірки входять в ОДИН умовний UPDATE — без окремого SELECT,
    // щоб автор не встиг прийняти заявку між перевіркою і зміною статусу.
    public async Task<bool> CancelPendingAsync(int applicationId, int applicantId)
    {
        if (applicationId <= 0 || applicantId <= 0) return false;

        const string sql = """
            UPDATE a
               SET a.Status = N'Cancelled', a.IsActive = 0
            FROM dbo.Applications AS a
            INNER JOIN dbo.Listings AS l ON l.ListingId = a.ListingId
            WHERE a.ApplicationId = @ApplicationId
              AND a.ApplicantId = @ApplicantId
              AND a.Status = N'Pending' AND a.IsActive = 1
              AND l.Status = N'Active'
              AND EXISTS (
                  SELECT 1 FROM dbo.Users AS u
                  WHERE u.UserId = @ApplicantId
                    AND u.IsBlocked = 0 AND u.Role = N'User'
              );
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@ApplicationId", SqlDbType.Int).Value = applicationId;
        command.Parameters.Add("@ApplicantId", SqlDbType.Int).Value = applicantId;
        return await command.ExecuteNonQueryAsync() == 1;
    }

    public async Task<ApplicationInbox> GetForUserAsync(int userId)
    {
        if (userId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));

        var result = new ApplicationInbox();
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        const string incomingSql = """
            SELECT a.ApplicationId, a.ListingId, l.Title, l.Type,
                   a.InitialText, a.Status, l.Status, a.CreatedAt, applicant.DisplayName
            FROM dbo.Applications AS a
            INNER JOIN dbo.Listings AS l ON l.ListingId = a.ListingId
            INNER JOIN dbo.Users AS applicant ON applicant.UserId = a.ApplicantId
            WHERE l.AuthorId = @UserId
            ORDER BY a.CreatedAt DESC, a.ApplicationId DESC;
            """;

        const string outgoingSql = """
            SELECT a.ApplicationId, a.ListingId, l.Title, l.Type,
                   a.InitialText, a.Status, l.Status, a.CreatedAt, author.DisplayName
            FROM dbo.Applications AS a
            INNER JOIN dbo.Listings AS l ON l.ListingId = a.ListingId
            INNER JOIN dbo.Users AS author ON author.UserId = l.AuthorId
            WHERE a.ApplicantId = @UserId
            ORDER BY a.CreatedAt DESC, a.ApplicationId DESC;
            """;

        result.Incoming.AddRange(await ReadListAsync(connection, incomingSql, userId));
        result.Outgoing.AddRange(await ReadListAsync(connection, outgoingSql, userId));
        return result;
    }

    private static async Task<List<ApplicationRecord>> ReadListAsync(
        SqlConnection connection, string sql, int userId)
    {
        var items = new List<ApplicationRecord>();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            items.Add(new ApplicationRecord
            {
                ApplicationId = reader.GetInt32(0),
                ListingId = reader.GetInt32(1),
                ListingTitle = reader.GetString(2),
                ListingType = reader.GetString(3),
                InitialText = reader.GetString(4),
                Status = reader.GetString(5),
                ListingStatus = reader.GetString(6),
                CreatedAt = reader.GetDateTime(7),
                OtherUserName = reader.GetString(8)
            });
        }

        return items;
    }
}
