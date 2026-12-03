using System.Data;
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

// Захист перевіряється двічі: [Authorize(Roles="Admin")] у Razor і поточна роль у SQL.
// Роль в cookie може бути застарілою після блокування / відкликання ролі.
public sealed partial class AdminRepository
{
    private readonly string _connectionString;

    public AdminRepository(string connectionString) => _connectionString = connectionString;

    private async Task<SqlConnection> OpenAsync()
    {
        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        return connection;
    }

    private static async Task EnsureAdminAsync(SqlConnection connection, int actorId)
    {
        if (actorId <= 0) throw new UnauthorizedAccessException();

        const string sql = """
            SELECT COUNT(*) FROM dbo.Users
            WHERE UserId = @AdminId AND Role = N'Admin' AND IsBlocked = 0;
            """;
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AdminId", SqlDbType.Int).Value = actorId;
        if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 1)
            throw new UnauthorizedAccessException("Права адміністратора відсутні.");
    }

    public async Task<AdminDashboard> GetDashboardAsync(int actorId)
    {
        await using var connection = await OpenAsync();
        await EnsureAdminAsync(connection, actorId);
        var result = new AdminDashboard();

        const string totalsSql = """
            SELECT (SELECT COUNT(*) FROM dbo.Users),
                   (SELECT COUNT(*) FROM dbo.Listings WHERE Status = N'Active'),
                   (SELECT COUNT(*) FROM dbo.Listings WHERE Status = N'Hidden'),
                   (SELECT COUNT(*) FROM dbo.Applications WHERE Status = N'Pending'),
                   (SELECT COUNT(*) FROM dbo.Listings WHERE ReportStatus = N'Pending');
            """;
        await using (var command = new SqlCommand(totalsSql, connection))
        await using (var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow))
        {
            if (await reader.ReadAsync())
            {
                result.TotalUsers = reader.GetInt32(0);
                result.ActiveListings = reader.GetInt32(1);
                result.HiddenListings = reader.GetInt32(2);
                result.PendingApplications = reader.GetInt32(3);
                result.PendingComplaints = reader.GetInt32(4);
            }
        }

        const string usersSql = """
            SELECT TOP (100) UserId, DisplayName, Email, Role, IsBlocked, CreatedAt
            FROM dbo.Users ORDER BY CreatedAt DESC, UserId DESC;
            """;
        await using (var command = new SqlCommand(usersSql, connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                result.Users.Add(new AdminUserItem
                {
                    UserId = reader.GetInt32(0),
                    DisplayName = reader.GetString(1),
                    Email = reader.GetString(2),
                    Role = reader.GetString(3),
                    IsBlocked = reader.GetBoolean(4),
                    CreatedAt = reader.GetDateTime(5)
                });
            }
        }

        const string categoriesSql = """
            SELECT c.CategoryId, c.Name, c.IsActive,
                   (SELECT COUNT(*) FROM dbo.Listings AS l
                    WHERE l.CategoryId = c.CategoryId AND l.Status = N'Active')
            FROM dbo.Categories AS c ORDER BY c.Name;
            """;
        await using (var command = new SqlCommand(categoriesSql, connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                result.Categories.Add(new AdminCategoryItem
                {
                    CategoryId = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    IsActive = reader.GetBoolean(2),
                    ActiveListingCount = reader.GetInt32(3)
                });
            }
        }

        // Усі локації для адміністратора (включно з вимкненими).
        const string locationsSql = """
            SELECT loc.LocationId, loc.District, loc.Name, loc.IsActive,
                   (SELECT COUNT(*) FROM dbo.Listings AS l
                    WHERE l.LocationId = loc.LocationId AND l.Status = N'Active'),
                   (SELECT COUNT(*) FROM dbo.Listings AS l
                    WHERE l.LocationId = loc.LocationId)
            FROM dbo.Locations AS loc ORDER BY loc.District, loc.Name;
            """;
        await using (var command = new SqlCommand(locationsSql, connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                result.Locations.Add(new AdminLocationItem
                {
                    LocationId = reader.GetInt32(0),
                    District = reader.GetString(1),
                    Name = reader.GetString(2),
                    IsActive = reader.GetBoolean(3),
                    ActiveListingCount = reader.GetInt32(4),
                    TotalListingCount = reader.GetInt32(5)
                });
            }
        }

        const string listingsSql = """
            SELECT TOP (100) l.ListingId, l.Title, l.Type, l.Status,
                   u.DisplayName, l.CreatedAt
            FROM dbo.Listings AS l
            INNER JOIN dbo.Users AS u ON u.UserId = l.AuthorId
            ORDER BY l.CreatedAt DESC, l.ListingId DESC;
            """;
        await using (var command = new SqlCommand(listingsSql, connection))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                result.Listings.Add(new AdminListingItem
                {
                    ListingId = reader.GetInt32(0),
                    Title = reader.GetString(1),
                    Type = reader.GetString(2),
                    Status = reader.GetString(3),
                    AuthorName = reader.GetString(4),
                    CreatedAt = reader.GetDateTime(5)
                });
            }
        }

        return result;
    }

    public async Task<bool> SetUserBlockedAsync(int actorId, int targetId, bool blocked)
    {
        if (actorId <= 0 || targetId <= 0 || actorId == targetId) return false;

        // Забороняємо змінювати адміністратора та самого себе незалежно від UI.
        const string sql = """
            UPDATE dbo.Users
            SET IsBlocked = @Blocked
            OUTPUT INSERTED.UserId
            WHERE UserId = @TargetId AND UserId <> @AdminId
              AND Role = N'User' AND IsBlocked <> @Blocked
              AND EXISTS (SELECT 1 FROM dbo.Users AS actor
                          WHERE actor.UserId = @AdminId
                            AND actor.Role = N'Admin' AND actor.IsBlocked = 0);
            """;
        await using var connection = await OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AdminId", SqlDbType.Int).Value = actorId;
        command.Parameters.Add("@TargetId", SqlDbType.Int).Value = targetId;
        command.Parameters.Add("@Blocked", SqlDbType.Bit).Value = blocked;
        return await command.ExecuteScalarAsync() is not null;
    }

    public async Task<bool> SetListingHiddenAsync(int actorId, int listingId, bool hidden)
    {
        if (actorId <= 0 || listingId <= 0) return false;

        const string sql = """
            UPDATE dbo.Listings
            SET Status = @NewStatus, UpdatedAt = SYSUTCDATETIME()
            OUTPUT INSERTED.ListingId
            WHERE ListingId = @ListingId AND Status = @OldStatus
              AND EXISTS (SELECT 1 FROM dbo.Users
                          WHERE UserId = @AdminId
                            AND Role = N'Admin' AND IsBlocked = 0);
            """;
        await using var connection = await OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AdminId", SqlDbType.Int).Value = actorId;
        command.Parameters.Add("@ListingId", SqlDbType.Int).Value = listingId;
        command.Parameters.Add("@OldStatus", SqlDbType.NVarChar, 12).Value = hidden ? "Active" : "Hidden";
        command.Parameters.Add("@NewStatus", SqlDbType.NVarChar, 12).Value = hidden ? "Hidden" : "Active";
        return await command.ExecuteScalarAsync() is not null;
    }

    public async Task<bool> SetCategoryActiveAsync(int actorId, int categoryId, bool active)
    {
        if (actorId <= 0 || categoryId <= 0) return false;

        // Не вимикаємо категорію з активними оголошеннями — їх тоді неможливо редагувати.
        const string sql = """
            UPDATE dbo.Categories
            SET IsActive = @Active
            OUTPUT INSERTED.CategoryId
            WHERE CategoryId = @CategoryId AND IsActive <> @Active
              AND (@Active = 1 OR NOT EXISTS (
                    SELECT 1 FROM dbo.Listings
                    WHERE CategoryId = @CategoryId AND Status = N'Active'))
              AND EXISTS (SELECT 1 FROM dbo.Users
                          WHERE UserId = @AdminId
                            AND Role = N'Admin' AND IsBlocked = 0);
            """;
        await using var connection = await OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AdminId", SqlDbType.Int).Value = actorId;
        command.Parameters.Add("@CategoryId", SqlDbType.Int).Value = categoryId;
        command.Parameters.Add("@Active", SqlDbType.Bit).Value = active;
        return await command.ExecuteScalarAsync() is not null;
    }

    public async Task<bool> CreateCategoryAsync(int actorId, string name)
    {
        if (actorId <= 0 || !AdminRules.IsValidCategoryName(name)) return false;

        // Дублікати зупиняємо у транзакції з HOLDLOCK на перевірці назви.
        const string sql = """
            SET XACT_ABORT ON;
            DECLARE @Created INT = 0;
            BEGIN TRANSACTION;
            IF EXISTS (SELECT 1 FROM dbo.Users WHERE UserId = @AdminId
                       AND Role = N'Admin' AND IsBlocked = 0)
               AND NOT EXISTS (SELECT 1 FROM dbo.Categories WITH (UPDLOCK, HOLDLOCK)
                               WHERE Name = @Name)
            BEGIN
                INSERT dbo.Categories (Name, IsActive) VALUES (@Name, 1);
                SET @Created = 1;
            END
            COMMIT TRANSACTION;
            SELECT @Created;
            """;
        await using var connection = await OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AdminId", SqlDbType.Int).Value = actorId;
        command.Parameters.Add("@Name", SqlDbType.NVarChar, 100).Value = name.Trim();
        return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
    }
}
