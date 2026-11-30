using System.Data;
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

public sealed class ReturnRepository
{
    private readonly string _connectionString;

    public ReturnRepository(string connectionString) => _connectionString = connectionString;

    public async Task<ReturnProgress?> GetForUserAsync(int applicationId, int userId)
    {
        if (applicationId <= 0 || userId <= 0) return null;

        // Перевірка доступу відбувається в SQL, незалежно від видимості кнопок.
        const string sql = """
            SELECT a.ApplicationId, a.Status, l.Status, l.Type, l.AuthorId, a.ApplicantId,
                   r.ReturnId, r.Status, r.InitiatedAt, r.ConfirmedAt
            FROM dbo.Applications AS a
            INNER JOIN dbo.Listings AS l ON l.ListingId = a.ListingId
            INNER JOIN dbo.Users AS author ON author.UserId = l.AuthorId
            INNER JOIN dbo.Users AS applicant ON applicant.UserId = a.ApplicantId
            LEFT JOIN dbo.[Returns] AS r ON r.ApplicationId = a.ApplicationId
            WHERE a.ApplicationId = @ApplicationId
              AND (l.AuthorId = @UserId OR a.ApplicantId = @UserId)
              AND a.Status IN (N'Accepted', N'Completed')
              AND author.IsBlocked = 0 AND applicant.IsBlocked = 0;
            """;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@ApplicationId", SqlDbType.Int).Value = applicationId;
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow);
        if (!await reader.ReadAsync()) return null;
        return new ReturnProgress
        {
            ApplicationId = reader.GetInt32(0),
            ApplicationStatus = reader.GetString(1),
            ListingStatus = reader.GetString(2),
            ListingType = reader.GetString(3),
            IsAuthor = reader.GetInt32(4) == userId,
            IsApplicant = reader.GetInt32(5) == userId,
            ReturnId = reader.IsDBNull(6) ? null : reader.GetInt32(6),
            Status = reader.IsDBNull(7) ? null : reader.GetString(7),
            InitiatedAt = reader.IsDBNull(8) ? null : reader.GetDateTime(8),
            ConfirmedAt = reader.IsDBNull(9) ? null : reader.GetDateTime(9)
        };
    }

    public async Task<int> InitiateAsync(int applicationId, int actorUserId)
    {
        if (applicationId <= 0 || actorUserId <= 0)
            throw new ArgumentOutOfRangeException(nameof(applicationId));

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        // Додаткова перевірка блокування; право ініціації перевіряє Stored Procedure.
        await EnsureUnblockedAsync(connection, actorUserId);
        await using var command = new SqlCommand("dbo.usp_InitiateReturn", connection)
        { CommandType = CommandType.StoredProcedure };
        command.Parameters.Add("@ApplicationId", SqlDbType.Int).Value = applicationId;
        command.Parameters.Add("@ActorUserId", SqlDbType.Int).Value = actorUserId;
        var returnId = command.Parameters.Add("@CreatedReturnId", SqlDbType.Int);
        returnId.Direction = ParameterDirection.Output;
        await command.ExecuteNonQueryAsync();
        return Convert.ToInt32(returnId.Value);
    }

    public async Task ConfirmAsync(int returnId, int actorUserId)
    {
        if (returnId <= 0 || actorUserId <= 0)
            throw new ArgumentOutOfRangeException(nameof(returnId));

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand("dbo.usp_ConfirmReturn", connection)
        { CommandType = CommandType.StoredProcedure };
        command.Parameters.Add("@ReturnId", SqlDbType.Int).Value = returnId;
        command.Parameters.Add("@ActorUserId", SqlDbType.Int).Value = actorUserId;
        await command.ExecuteNonQueryAsync();
    }

    private static async Task EnsureUnblockedAsync(SqlConnection connection, int userId)
    {
        const string sql = "SELECT IsBlocked FROM dbo.Users WHERE UserId = @UserId;";
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
        var blocked = await command.ExecuteScalarAsync();
        if (blocked is not bool isBlocked || isBlocked)
            throw new InvalidOperationException("Обліковий запис недоступний.");
    }
}
