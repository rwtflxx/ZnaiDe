-- Лише локальна навчальна БД. Оновлює тільки відомі демо-акаунти.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() <> N'ZnaiDeDB' THROW 51411, N'Оберіть ZnaiDeDB.', 1;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @Names TABLE (Email NVARCHAR(255) PRIMARY KEY, OldName NVARCHAR(100), NewName NVARCHAR(100), Role NVARCHAR(10));
    INSERT @Names VALUES
        (N'admin@znaide.test', N'Адміністратор (демо)', N'Адміністратор', N'Admin'),
        (N'andrii@znaide.test', N'Андрій (демо)', N'Андрій', N'User'),
        (N'olena@znaide.test', N'Олена (демо)', N'Олена', N'User'),
        (N'demo38-1@znaide.test', N'Марія (демо 38)', N'Марія', N'User'),
        (N'demo38-2@znaide.test', N'Олег (демо 38)', N'Олег', N'User'),
        (N'demo38-3@znaide.test', N'Ірина (демо 38)', N'Ірина', N'User'),
        (N'demo38-4@znaide.test', N'Дмитро (демо 38)', N'Дмитро', N'User'),
        (N'demo38-5@znaide.test', N'Софія (демо 38)', N'Софія', N'User'),
        (N'demo38-6@znaide.test', N'Максим (демо 38)', N'Максим', N'User');
    UPDATE u SET DisplayName = n.NewName
    FROM dbo.Users u JOIN @Names n ON u.Email = n.Email
    WHERE u.DisplayName = n.OldName AND u.Role = n.Role;
    DECLARE @Changed INT = @@ROWCOUNT;
    -- Local seed accounts use non-deliverable .test addresses.
    UPDATE u SET EmailConfirmed = 1
    FROM dbo.Users u JOIN @Names n ON u.Email = n.Email
    WHERE u.Role = n.Role AND u.EmailConfirmed = 0;
    DECLARE @Confirmed INT = @@ROWCOUNT;
    COMMIT TRANSACTION;
    SELECT @Changed AS UpdatedUsers, @Confirmed AS ConfirmedDemoUsers;
    SELECT u.UserId, u.DisplayName, u.Role FROM dbo.Users u
    JOIN @Names n ON u.Email = n.Email ORDER BY u.UserId;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
