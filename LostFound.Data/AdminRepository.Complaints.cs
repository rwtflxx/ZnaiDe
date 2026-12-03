using System.Data;
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

public sealed partial class AdminRepository
{
    public async Task<AdminComplaintOverview> GetComplaintsAsync(int adminId)
    {
        await using var connection = await OpenAsync();
        await EnsureAdminAsync(connection, adminId);
        var result = new AdminComplaintOverview();

        const string countSql = """
            SELECT COUNT(*) FROM dbo.Listings WHERE ReportStatus = N'Pending';
            """;
        await using (var count = new SqlCommand(countSql, connection))
            result.PendingCount = Convert.ToInt32(await count.ExecuteScalarAsync());

        const string listSql = """
            SELECT TOP (100) l.ListingId, l.Title, l.Status, l.ReportStatus,
                   l.ReportReason, l.ReportNote, l.ReportedAt,
                   author.DisplayName AS AuthorName,
                   reporter.DisplayName AS ReporterName,
                   l.ReportReviewedAt
            FROM dbo.Listings AS l
            JOIN dbo.Users AS author ON author.UserId = l.AuthorId
            JOIN dbo.Users AS reporter ON reporter.UserId = l.ReportedById
            WHERE l.ReportStatus <> N'None'
            ORDER BY CASE WHEN l.ReportStatus = N'Pending' THEN 0 ELSE 1 END,
                     l.ReportedAt DESC, l.ListingId DESC;
            """;
        await using var command = new SqlCommand(listSql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Items.Add(new AdminComplaintItem
            {
                ListingId = reader.GetInt32(0),
                Title = reader.GetString(1),
                ListingStatus = reader.GetString(2),
                ComplaintStatus = reader.GetString(3),
                Reason = reader.GetString(4),
                Note = reader.IsDBNull(5) ? null : reader.GetString(5),
                ReportedAt = reader.GetDateTime(6),
                AuthorName = reader.GetString(7),
                ReporterName = reader.GetString(8),
                ReviewedAt = reader.IsDBNull(9) ? null : reader.GetDateTime(9)
            });
        }
        return result;
    }

    public async Task<bool> ResolveComplaintAsync(int adminId, int listingId, string decision)
    {
        if (adminId <= 0 || listingId <= 0 ||
            !ListingComplaintRules.IsValidDecision(decision)) return false;

        bool hide = decision == "Hide";
        const string sql = """
            UPDATE l
            SET ReportStatus = CASE WHEN @Hide = 1 THEN N'Actioned' ELSE N'Dismissed' END,
                ReportReviewedById = @AdminId,
                ReportReviewedAt = SYSUTCDATETIME(),
                Status = CASE WHEN @Hide = 1 THEN N'Hidden' ELSE l.Status END,
                UpdatedAt = SYSUTCDATETIME()
            OUTPUT INSERTED.ListingId
            FROM dbo.Listings AS l
            WHERE l.ListingId = @ListingId AND l.ReportStatus = N'Pending'
              AND (@Hide = 0 OR l.Status IN (N'Active', N'Hidden'))
              AND EXISTS (SELECT 1 FROM dbo.Users AS actor
                          WHERE actor.UserId = @AdminId AND actor.Role = N'Admin'
                            AND actor.IsBlocked = 0);
            """;
        await using var connection = await OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AdminId", SqlDbType.Int).Value = adminId;
        command.Parameters.Add("@ListingId", SqlDbType.Int).Value = listingId;
        command.Parameters.Add("@Hide", SqlDbType.Bit).Value = hide;
        return await command.ExecuteScalarAsync() is not null;
    }
}
