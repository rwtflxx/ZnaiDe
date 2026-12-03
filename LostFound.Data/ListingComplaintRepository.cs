using System.Data;
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

public sealed class ListingComplaintRepository
{
    private readonly string _connectionString;
    public ListingComplaintRepository(string connectionString) => _connectionString = connectionString;

    // Один запис скарги на одне оголошення. Атомарний UPDATE захищає від
    // одночасних повторних скарг. Перевірка ролі й автора виконується в SQL,
    // а не лише в інтерфейсі.
    public async Task<bool> SubmitAsync(int listingId, int reporterId, string reason, string? note)
    {
        note = note?.Trim();
        if (listingId <= 0 || reporterId <= 0 ||
            !ListingComplaintRules.IsValidReason(reason) ||
            !ListingComplaintRules.IsValidNote(note)) return false;

        const string sql = """
            UPDATE l
            SET ReportStatus = N'Pending', ReportReason = @Reason,
                ReportNote = NULLIF(@Note, N''), ReportedById = @ReporterId,
                ReportedAt = SYSUTCDATETIME(),
                ReportReviewedById = NULL, ReportReviewedAt = NULL
            OUTPUT INSERTED.ListingId
            FROM dbo.Listings AS l
            WHERE l.ListingId = @ListingId AND l.Status = N'Active'
              AND l.AuthorId <> @ReporterId AND l.ReportStatus = N'None'
              AND EXISTS (SELECT 1 FROM dbo.Users AS u
                          WHERE u.UserId = @ReporterId AND u.Role = N'User'
                            AND u.IsBlocked = 0 AND u.EmailConfirmed = 1);
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@ListingId", SqlDbType.Int).Value = listingId;
        command.Parameters.Add("@ReporterId", SqlDbType.Int).Value = reporterId;
        command.Parameters.Add("@Reason", SqlDbType.NVarChar, 24).Value = reason;
        command.Parameters.Add("@Note", SqlDbType.NVarChar, 500).Value = note is { Length: > 0 } ? note : "";
        return await command.ExecuteScalarAsync() is not null;
    }
}
