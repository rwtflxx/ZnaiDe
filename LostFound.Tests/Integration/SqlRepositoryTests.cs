using LostFound.Data;
using Microsoft.Data.SqlClient;
using System.Text.RegularExpressions;

namespace LostFound.Tests.Integration;

// Opt-in: ordinary unit tests never connect to a database.
public sealed class SqlFactAttribute : FactAttribute
{
    public SqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ZNAIDE_TEST_SQL")))
            Skip = "Set ZNAIDE_TEST_SQL to enable SQL Server integration tests.";
    }
}

public sealed class SqlRepositoryTests : IAsyncLifetime
{
    private readonly string _database = "ZnaiDeTest_" + Guid.NewGuid().ToString("N");
    private string _master = "";
    private string _connection = "";
    private bool _created;
    private int _admin, _owner, _applicant, _category, _location;

    public async Task InitializeAsync()
    {
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ZNAIDE_TEST_SQL")
            ?? throw new InvalidOperationException("Missing ZNAIDE_TEST_SQL"));
        builder.InitialCatalog = "master";
        builder.Pooling = false;
        _master = builder.ConnectionString;
        builder.InitialCatalog = _database;
        _connection = builder.ConnectionString;
        try
        {
            await ExecuteAsync(_master, $"CREATE DATABASE [{_database}];");
            _created = true;
            string[] scripts = ["02_CreateTables.sql", "03_Indexes.sql", "05_StoredProcedures.sql",
                "12_AddEmailCodeConfirmation.sql", "14_AddPasswordReset.sql", "15_AddReturnReminders.sql",
                "16_AddUserProfile.sql", "17_AddListingComplaints.sql"];
            foreach (var script in scripts)
            {
                var sql = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "IntegrationSql", script));
                // Remove ONLY the known database selector. All batches run on the generated test DB.
                sql = Regex.Replace(sql, @"(?im)^\s*USE\s+(?:\[ZnaiDeDB\]|ZnaiDeDB)\s*;\s*$", "");
                if (Regex.IsMatch(sql, @"(?im)^\s*USE\s+"))
                    throw new InvalidOperationException("Unexpected database selector in " + script);
                foreach (var batch in Regex.Split(sql, @"(?im)^\s*GO\s*$"))
                    if (!string.IsNullOrWhiteSpace(batch)) await ExecuteAsync(_connection, batch);
            }
            Assert.Equal(9, await ScalarAsync("SELECT COUNT(*) FROM sys.tables WHERE schema_id = SCHEMA_ID(N'dbo');"));
            var users = new UserRepository(_connection);
            _admin = await users.CreateAsync("Test Admin", "admin@example.test", "test-hash");
            await ExecuteAsync(_connection, "UPDATE dbo.Users SET Role=N'Admin' WHERE Email=N'admin@example.test';");
            _owner = await CreateConfirmedUserAsync("owner@example.test");
            _applicant = await CreateConfirmedUserAsync("applicant@example.test");
            var admin = new AdminRepository(_connection);
            Assert.True(await admin.CreateCategoryAsync(_admin, "Base category"));
            Assert.True(await admin.CreateLocationAsync(_admin, "Test district", "Base location"));
            _category = Assert.Single(await new CategoryRepository(_connection).GetAllAsync()).CategoryId;
            _location = Assert.Single(await new LocationRepository(_connection).GetAllAsync()).LocationId;
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async Task DisposeAsync()
    {
        if (!_created) return;
        // Never drop a name supplied by configuration or an existing working database.
        if (!Regex.IsMatch(_database, @"^ZnaiDeTest_[a-f0-9]{32}$")) throw new InvalidOperationException("Unsafe test database name");
        await ExecuteAsync(_master, $"ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_database}];");
        _created = false;
    }

    private static async Task ExecuteAsync(string connection, string sql)
    {
        await using var db = new SqlConnection(connection);
        await db.OpenAsync();
        await using var cmd = new SqlCommand(sql, db) { CommandTimeout = 120 };
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task<int> ScalarAsync(string sql, int id = 0)
    {
        await using var db = new SqlConnection(_connection);
        await db.OpenAsync();
        await using var cmd = new SqlCommand(sql, db);
        cmd.Parameters.Add("@id", System.Data.SqlDbType.Int).Value = id;
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    private async Task<int> CreateConfirmedUserAsync(string email)
    {
        var users = new UserRepository(_connection);
        var id = await users.CreateAsync("Test User", email, "test-hash");
        Assert.True(await users.IssueEmailCodeAsync(id, "test-token"));
        Assert.True(await users.ConfirmEmailCodeAsync(id, "test-token"));
        return id;
    }

    private NewListing NewItem() => new()
    {
        AuthorId = _owner, CategoryId = _category, LocationId = _location,
        Title = "Test item", Description = "Test description", Type = "Found", EventDate = DateTime.UtcNow.Date
    };

    [SqlFact]
    public async Task Users_CreateReadUpdateBlock()
    {
        var users = new UserRepository(_connection);
        var id = await CreateConfirmedUserAsync("new@example.test");
        Assert.Equal(id, (await users.GetByEmailAsync("new@example.test"))!.UserId);
        Assert.True(await users.UpdateProfileAsync(id, "Updated User", null));
        Assert.Equal("Updated User", (await users.GetProfileByIdAsync(id))!.DisplayName);
        var admin = new AdminRepository(_connection);
        Assert.False(await admin.SetUserBlockedAsync(_owner, id, true));
        Assert.True(await admin.SetUserBlockedAsync(_admin, id, true));
        Assert.True((await users.GetByEmailAsync("new@example.test"))!.IsBlocked);
        Assert.True(await admin.SetUserBlockedAsync(_admin, id, false));
        Assert.False((await users.GetByEmailAsync("new@example.test"))!.IsBlocked);
    }

    [SqlFact]
    public async Task Catalog_CreateReadUpdateDeactivate()
    {
        var admin = new AdminRepository(_connection);
        var categories = new CategoryRepository(_connection);
        var locations = new LocationRepository(_connection);
        Assert.True(await admin.CreateCategoryAsync(_admin, "New category"));
        var category = Assert.Single(await categories.GetAllAsync(), c => c.Name == "New category");
        Assert.True(await admin.RenameCategoryAsync(_admin, category.CategoryId, "Updated category"));
        Assert.Contains(await categories.GetAllAsync(), c => c.CategoryId == category.CategoryId && c.Name == "Updated category");
        Assert.True(await admin.SetCategoryActiveAsync(_admin, category.CategoryId, false));
        Assert.DoesNotContain(await categories.GetAllAsync(), c => c.CategoryId == category.CategoryId);
        Assert.True(await admin.CreateLocationAsync(_admin, "New district", "New location"));
        var location = Assert.Single(await locations.GetAllAsync(), l => l.Name == "New location");
        Assert.True(await admin.RenameLocationAsync(_admin, location.LocationId, "New district", "Updated location"));
        Assert.Contains(await locations.GetAllAsync(), l => l.LocationId == location.LocationId && l.Name == "Updated location");
        Assert.True(await admin.SetLocationActiveAsync(_admin, location.LocationId, false));
        Assert.DoesNotContain(await locations.GetAllAsync(), l => l.LocationId == location.LocationId);
    }

    [SqlFact]
    public async Task ListingsAndPhotos_CreateReadUpdateDelete()
    {
        var create = new ListingCreateRepository(_connection);
        var read = new ListingRepository(_connection);
        var manage = new ListingManageRepository(_connection);
        var id = await create.CreateWithPhotoAsync(NewItem(), "listings/old.png", "old.png", "image/png", 100);
        Assert.Equal("listings/old.png", Assert.Single((await read.GetDetailsAsync(id))!.Photos).StorageKey);
        var item = (await manage.GetForOwnerAsync(id, _owner))!;
        item.Title = "Updated item";
        Assert.False(await manage.UpdateAsync(item, _applicant));
        Assert.True((await manage.UpdateWithPhotoAsync(item, _owner, new("listings/new.png", "new.png", "image/png", 200), false)).Saved);
        var details = (await read.GetDetailsAsync(id))!;
        Assert.Equal("Updated item", details.Title);
        Assert.Equal("listings/new.png", Assert.Single(details.Photos).StorageKey);
        Assert.True((await manage.UpdateWithPhotoAsync(item, _owner, null, true)).Saved);
        Assert.Empty((await read.GetDetailsAsync(id))!.Photos);
        Assert.Equal(0, await ScalarAsync("SELECT COUNT(*) FROM dbo.ListingPhotos WHERE ListingId=@id", id));
        Assert.True(await manage.CloseAsync(id, _owner));
        Assert.Null(await read.GetDetailsAsync(id));
        Assert.Equal(1, await ScalarAsync("SELECT COUNT(*) FROM dbo.Listings WHERE ListingId=@id AND Status=N'Closed'", id));
    }

    [SqlFact]
    public async Task ActiveListings_FilterByEventDateAndOtherParameters()
    {
        var create = new ListingCreateRepository(_connection);
        var read = new ListingRepository(_connection);
        var day = DateTime.UtcNow.Date.AddDays(-2);
        var before = NewItem();
        before.EventDate = day.AddDays(-1);
        var beforeId = await create.CreateAsync(before);
        var match = NewItem();
        match.EventDate = day;
        var matchId = await create.CreateAsync(match);
        var after = NewItem();
        after.EventDate = day.AddDays(1);
        var afterId = await create.CreateAsync(after);

        Assert.Equal(3, (await read.GetActiveAsync()).Count);
        Assert.Equal(matchId, Assert.Single(await read.GetActiveAsync(
            type: "Found", search: "Test item", categoryId: _category,
            district: "Test district", dateFrom: day, dateTo: day)).ListingId);
        Assert.Equal(new[] { beforeId, matchId }, (await read.GetActiveAsync(dateTo: day))
            .Select(x => x.ListingId).OrderBy(x => x).ToArray());
        Assert.Equal(new[] { matchId, afterId }, (await read.GetActiveAsync(dateFrom: day))
            .Select(x => x.ListingId).OrderBy(x => x).ToArray());
        Assert.Empty(await read.GetActiveAsync(dateTo: day.AddDays(-2)));
        Assert.Empty(await read.GetActiveAsync(type: "Lost", dateFrom: day, dateTo: day));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            read.GetActiveAsync(dateFrom: day.AddDays(1), dateTo: day));
    }

    [SqlFact]
    public async Task CreateListingWithPhoto_RollsBackWhenSecondInsertFails()
    {
        var create = new ListingCreateRepository(_connection);
        // Zero bytes violates CK_ListingPhotos_FileSize AFTER the first INSERT.
        var ex = await Assert.ThrowsAsync<SqlException>(() => create.CreateWithPhotoAsync(NewItem(), "listings/bad.png", "bad.png", "image/png", 0));
        Assert.Equal(547, ex.Number);
        Assert.Equal(0, await ScalarAsync("SELECT COUNT(*) FROM dbo.Listings"));
        Assert.Equal(0, await ScalarAsync("SELECT COUNT(*) FROM dbo.ListingPhotos"));
    }

    [SqlFact]
    public async Task ApplicationsMessagesAttachmentsReturns_FullWorkflow()
    {
        var create = new ListingCreateRepository(_connection);
        var applications = new ApplicationRepository(_connection);
        var chat = new ChatRepository(_connection);
        var returns = new ReturnRepository(_connection);
        var cancelledListing = await create.CreateAsync(NewItem());
        var cancelled = await applications.SubmitAsync(cancelledListing, _applicant, "Test request");
        Assert.False(await applications.CancelPendingAsync(cancelled, _owner));
        Assert.True(await applications.CancelPendingAsync(cancelled, _applicant));
        Assert.Equal(1, await ScalarAsync("SELECT COUNT(*) FROM dbo.Applications WHERE ApplicationId=@id AND Status=N'Cancelled'", cancelled));
        var id = await create.CreateAsync(NewItem());
        var application = await applications.SubmitAsync(id, _applicant, "Test request");
        Assert.Contains((await applications.GetForUserAsync(_applicant)).Outgoing, a => a.ApplicationId == application && a.Status == "Pending");
        await applications.DecideAsync(application, _owner, "Accepted");
        Assert.False(await applications.CancelPendingAsync(application, _applicant));
        var key = Guid.NewGuid().ToString("N") + ".png";
        await chat.SendAsync(application, _applicant, "Test message", new NewChatAttachment
        { StorageKey = key, OriginalFileName = "photo.png", ContentType = "image/png", FileSizeBytes = 100 });
        var message = Assert.Single((await chat.GetForUserAsync(application, _owner))!.Messages);
        var attachment = Assert.Single(message.Attachments);
        Assert.Equal(key, (await chat.GetAttachmentForUserAsync(application, attachment.AttachmentId, _owner))!.StorageKey);
        Assert.False(await chat.EditMessageAsync(application, message.MessageId, _owner, "Forbidden"));
        Assert.Null(await chat.DeleteMessageAsync(application, message.MessageId, _owner));
        Assert.True(await chat.EditMessageAsync(application, message.MessageId, _applicant, "Updated message"));
        Assert.Equal("Updated message", Assert.Single((await chat.GetForUserAsync(application, _owner))!.Messages).Body);
        Assert.Equal(key, Assert.Single((await chat.DeleteMessageAsync(application, message.MessageId, _applicant))!));
        Assert.Empty((await chat.GetForUserAsync(application, _owner))!.Messages);
        Assert.Equal(0, await ScalarAsync("SELECT COUNT(*) FROM dbo.MessageAttachments WHERE MessageId=@id", message.MessageId));
        var returnId = await returns.InitiateAsync(application, _owner);
        Assert.Equal("Pending", (await returns.GetForUserAsync(application, _applicant))!.Status);
        await returns.ConfirmAsync(returnId, _applicant);
        var progress = (await returns.GetForUserAsync(application, _owner))!;
        Assert.Equal("Confirmed", progress.Status);
        Assert.Equal("Completed", progress.ApplicationStatus);
        Assert.Equal("Closed", progress.ListingStatus);
    }
}
