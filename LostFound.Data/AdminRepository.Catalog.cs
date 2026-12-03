using System.Data;
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

// CRUD довідників без збільшення кількості таблиць.
// "Delete" тут означає IsActive = 0: записи з посиланнями залишаються цілісними.
public sealed partial class AdminRepository
{
    public async Task<bool> RenameCategoryAsync(int actorId, int categoryId, string newName)
    {
        if (actorId <= 0 || categoryId <= 0 || !AdminCatalogRules.ValidCategoryName(newName)) return false;
        const string sql = """
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            DECLARE @Changed BIT = 0;
            IF EXISTS (SELECT 1 FROM dbo.Users WHERE UserId = @AdminId AND Role = N'Admin' AND IsBlocked = 0)
               AND NOT EXISTS (SELECT 1 FROM dbo.Categories WITH (UPDLOCK, HOLDLOCK)
                               WHERE Name = @Name AND CategoryId <> @Id)
            BEGIN
                UPDATE dbo.Categories SET Name = @Name
                WHERE CategoryId = @Id AND Name <> @Name;
                IF @@ROWCOUNT = 1 SET @Changed = 1;
            END
            COMMIT TRANSACTION;
            SELECT @Changed;
            """;
        await using var connection = await OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AdminId", SqlDbType.Int).Value = actorId;
        command.Parameters.Add("@Id", SqlDbType.Int).Value = categoryId;
        command.Parameters.Add("@Name", SqlDbType.NVarChar, 100).Value = newName.Trim();
        return Convert.ToBoolean(await command.ExecuteScalarAsync());
    }

    public async Task<bool> CreateLocationAsync(int actorId, string district, string name)
    {
        if (actorId <= 0 || !AdminCatalogRules.ValidLocation(district, name)) return false;
        const string sql = """
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            DECLARE @Created BIT = 0;
            IF EXISTS (SELECT 1 FROM dbo.Users WHERE UserId = @AdminId AND Role = N'Admin' AND IsBlocked = 0)
               AND NOT EXISTS (SELECT 1 FROM dbo.Locations WITH (UPDLOCK, HOLDLOCK)
                               WHERE District = @District AND Name = @Name)
            BEGIN
                INSERT dbo.Locations (District, Name, IsActive) VALUES (@District, @Name, 1);
                SET @Created = 1;
            END
            COMMIT TRANSACTION;
            SELECT @Created;
            """;
        await using var connection = await OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AdminId", SqlDbType.Int).Value = actorId;
        command.Parameters.Add("@District", SqlDbType.NVarChar, 100).Value = district.Trim();
        command.Parameters.Add("@Name", SqlDbType.NVarChar, 150).Value = name.Trim();
        return Convert.ToBoolean(await command.ExecuteScalarAsync());
    }

    public async Task<bool> RenameLocationAsync(int actorId, int locationId, string district, string name)
    {
        if (actorId <= 0 || locationId <= 0 || !AdminCatalogRules.ValidLocation(district, name)) return false;
        // Зміна дозволена лише для локацій, на які ще немає посилань у Listings.
        const string sql = """
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            DECLARE @Changed BIT = 0;
            IF EXISTS (SELECT 1 FROM dbo.Users WHERE UserId = @AdminId AND Role = N'Admin' AND IsBlocked = 0)
               AND NOT EXISTS (SELECT 1 FROM dbo.Locations WITH (UPDLOCK, HOLDLOCK)
                               WHERE District = @District AND Name = @Name AND LocationId <> @Id)
               AND NOT EXISTS (SELECT 1 FROM dbo.Listings WHERE LocationId = @Id)
            BEGIN
                UPDATE dbo.Locations
                   SET District = @District, Name = @Name
                WHERE LocationId = @Id AND (District <> @District OR Name <> @Name);
                IF @@ROWCOUNT = 1 SET @Changed = 1;
            END
            COMMIT TRANSACTION;
            SELECT @Changed;
            """;
        await using var connection = await OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AdminId", SqlDbType.Int).Value = actorId;
        command.Parameters.Add("@Id", SqlDbType.Int).Value = locationId;
        command.Parameters.Add("@District", SqlDbType.NVarChar, 100).Value = district.Trim();
        command.Parameters.Add("@Name", SqlDbType.NVarChar, 150).Value = name.Trim();
        return Convert.ToBoolean(await command.ExecuteScalarAsync());
    }

    public async Task<bool> SetLocationActiveAsync(int actorId, int locationId, bool active)
    {
        if (actorId <= 0 || locationId <= 0) return false;
        const string sql = """
            UPDATE dbo.Locations
               SET IsActive = @Active
            OUTPUT INSERTED.LocationId
            WHERE LocationId = @Id AND IsActive <> @Active
              AND (@Active = 1 OR NOT EXISTS
                   (SELECT 1 FROM dbo.Listings
                    WHERE LocationId = @Id AND Status = N'Active'))
              AND EXISTS (SELECT 1 FROM dbo.Users
                          WHERE UserId = @AdminId AND Role = N'Admin' AND IsBlocked = 0);
            """;
        await using var connection = await OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@AdminId", SqlDbType.Int).Value = actorId;
        command.Parameters.Add("@Id", SqlDbType.Int).Value = locationId;
        command.Parameters.Add("@Active", SqlDbType.Bit).Value = active;
        return await command.ExecuteScalarAsync() is not null;
    }
}
