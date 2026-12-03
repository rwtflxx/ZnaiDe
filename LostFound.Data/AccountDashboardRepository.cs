using Microsoft.Data.SqlClient;
using System.Data;

namespace LostFound.Data;

public sealed class AccountDashboardRepository
{
    private readonly string _connectionString;

    public AccountDashboardRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<AccountDashboard?> GetForUserAsync(int userId)
    {
        if (userId <= 0) return null;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        const string userSql = """
            SELECT UserId, DisplayName, Email, Role, IsBlocked, CreatedAt, Phone,
                   CAST(CASE WHEN AvatarData IS NULL THEN 0 ELSE 1 END AS bit) AS HasAvatar
            FROM dbo.Users
            WHERE UserId = @UserId;
            """;

        var dashboard = new AccountDashboard();

        await using (var command = new SqlCommand(userSql, connection))
        {
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow);
            if (!await reader.ReadAsync()) return null;

            dashboard.User = new UserAccount
            {
                UserId = reader.GetInt32(0),
                DisplayName = reader.GetString(1),
                Email = reader.GetString(2),
                Role = reader.GetString(3),
                IsBlocked = reader.GetBoolean(4),
                CreatedAt = reader.GetDateTime(5),
                Phone = reader.IsDBNull(6) ? null : reader.GetString(6),
                HasAvatar = reader.GetBoolean(7)
            };
        }

        // Не показуємо навіть список оголошень заблокованому користувачу.
        if (dashboard.User.IsBlocked) return dashboard;

        const string listingsSql = """
            SELECT l.ListingId, l.Title, l.Type, l.Status,
                   c.Name, loc.District, loc.Name, l.EventDate
            FROM dbo.Listings AS l
            INNER JOIN dbo.Categories AS c ON c.CategoryId = l.CategoryId
            INNER JOIN dbo.Locations AS loc ON loc.LocationId = l.LocationId
            WHERE l.AuthorId = @UserId
            ORDER BY l.CreatedAt DESC, l.ListingId DESC;
            """;

        await using (var command = new SqlCommand(listingsSql, connection))
        {
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                dashboard.Listings.Add(new AccountListing
                {
                    ListingId = reader.GetInt32(0),
                    Title = reader.GetString(1),
                    Type = reader.GetString(2),
                    Status = reader.GetString(3),
                    CategoryName = reader.GetString(4),
                    District = reader.GetString(5),
                    LocationName = reader.GetString(6),
                    EventDate = reader.GetDateTime(7)
                });
            }
        }

        return dashboard;
    }
}
