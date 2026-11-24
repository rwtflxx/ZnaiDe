-- ЗнайДе: 05 / Приклад серверної бізнес-логіки у SQL Server.
-- Виконувати після 01–03. Усі операції з перевіркою доступу на рівні БД;
-- на вебрівні обов'язково перевіряти, що ActorId отримано з автентифікованої сесії.
USE [ZnaiDeDB];
GO

-- Обов'язкова для курсової транзакція: INSERT в Listings + ListingPhotos (дві FK-пов'язані таблиці).
CREATE OR ALTER PROCEDURE dbo.usp_CreateListingWithPhoto
    @AuthorId INT,
    @CategoryId INT,
    @LocationId INT,
    @Type NVARCHAR(10),
    @Title NVARCHAR(150),
    @Description NVARCHAR(2000),
    @EventDate DATE,
    @PhotoStorageKey NVARCHAR(450),
    @PhotoOriginalFileName NVARCHAR(255),
    @PhotoContentType NVARCHAR(50),
    @PhotoSizeBytes BIGINT,
    @CreatedListingId INT OUTPUT,
    @PlaceDetails NVARCHAR(250) = NULL,
    @Latitude DECIMAL(9,6) = NULL,
    @Longitude DECIMAL(9,6) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserId = @AuthorId AND IsBlocked = 0)
            THROW 51001, N'Автор не існує або заблокований.', 1;
        IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE CategoryId = @CategoryId AND IsActive = 1)
            THROW 51002, N'Категорія неактивна або не існує.', 1;
        IF NOT EXISTS (SELECT 1 FROM dbo.Locations WHERE LocationId = @LocationId AND IsActive = 1)
            THROW 51003, N'Локація неактивна або не існує.', 1;
        IF NULLIF(LTRIM(RTRIM(@PhotoStorageKey)), N'') IS NULL
            THROW 51004, N'Потрібен ключ фото для цього варіанта створення оголошення.', 1;

        INSERT dbo.Listings(AuthorId, CategoryId, LocationId, Type, Title, Description,
                            PlaceDetails, EventDate, Latitude, Longitude)
        VALUES (@AuthorId, @CategoryId, @LocationId, @Type, @Title, @Description,
                @PlaceDetails, @EventDate, @Latitude, @Longitude);
        SET @CreatedListingId = CONVERT(INT, SCOPE_IDENTITY());

        INSERT dbo.ListingPhotos(ListingId, StorageKey, OriginalFileName, ContentType,
                                  FileSizeBytes, IsPrimary)
        VALUES (@CreatedListingId, @PhotoStorageKey, @PhotoOriginalFileName,
                @PhotoContentType, @PhotoSizeBytes, 1);

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_SubmitApplication
    @ListingId INT,
    @ApplicantId INT,
    @InitialText NVARCHAR(1000),
    @CreatedApplicationId INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        DECLARE @AuthorId INT, @ListingStatus NVARCHAR(12);
        SELECT @AuthorId = AuthorId, @ListingStatus = Status
        FROM dbo.Listings WITH (UPDLOCK, HOLDLOCK) WHERE ListingId = @ListingId;

        IF @AuthorId IS NULL OR @ListingStatus <> N'Active'
            THROW 51010, N'Це оголошення не приймає нових заявок.', 1;
        IF @AuthorId = @ApplicantId
            THROW 51011, N'Не можна подати заявку на своє оголошення.', 1;
        IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserId = @ApplicantId AND IsBlocked = 0)
            THROW 51012, N'Заявник не існує або заблокований.', 1;
        IF EXISTS (SELECT 1 FROM dbo.Applications
                   WHERE ListingId = @ListingId AND ApplicantId = @ApplicantId AND IsActive = 1)
            THROW 51013, N'Активна заявка на це оголошення вже існує.', 1;

        INSERT dbo.Applications(ListingId, ApplicantId, InitialText)
        VALUES (@ListingId, @ApplicantId, @InitialText);
        SET @CreatedApplicationId = CONVERT(INT, SCOPE_IDENTITY());
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_DecideApplication
    @ApplicationId INT,
    @ActorUserId INT,
    @Decision NVARCHAR(16) -- Accepted або Rejected
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        IF @Decision NOT IN (N'Accepted', N'Rejected')
            THROW 51020, N'Рішення має бути Accepted або Rejected.', 1;

        DECLARE @AuthorId INT, @ApplicationStatus NVARCHAR(16), @ListingStatus NVARCHAR(12);
        SELECT @AuthorId = l.AuthorId, @ApplicationStatus = a.Status, @ListingStatus = l.Status
        FROM dbo.Applications AS a WITH (UPDLOCK, HOLDLOCK)
        INNER JOIN dbo.Listings AS l ON l.ListingId = a.ListingId
        WHERE a.ApplicationId = @ApplicationId;

        IF @AuthorId IS NULL OR @AuthorId <> @ActorUserId
            THROW 51021, N'Лише автор оголошення може розглянути заявку.', 1;
        IF @ApplicationStatus <> N'Pending' OR @ListingStatus <> N'Active'
            THROW 51022, N'Заявка або оголошення не підходить для цієї дії.', 1;

        UPDATE dbo.Applications
        SET Status = @Decision,
            IsActive = CASE WHEN @Decision = N'Accepted' THEN 1 ELSE 0 END,
            ReviewedAt = SYSUTCDATETIME()
        WHERE ApplicationId = @ApplicationId;
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_InitiateReturn
    @ApplicationId INT,
    @ActorUserId INT,
    @CreatedReturnId INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        DECLARE @ListingId INT, @AuthorId INT, @ApplicationStatus NVARCHAR(16), @ListingStatus NVARCHAR(12);
        SELECT @ListingId = l.ListingId, @AuthorId = l.AuthorId,
               @ApplicationStatus = a.Status, @ListingStatus = l.Status
        FROM dbo.Listings AS l WITH (UPDLOCK, HOLDLOCK)
        INNER JOIN dbo.Applications AS a ON a.ListingId = l.ListingId
        WHERE a.ApplicationId = @ApplicationId;

        IF @ListingId IS NULL OR @AuthorId <> @ActorUserId
            THROW 51030, N'Повернення може ініціювати лише автор оголошення.', 1;
        IF @ApplicationStatus <> N'Accepted' OR @ListingStatus <> N'Active'
            THROW 51031, N'Повернення можливе лише для прийнятої заявки на активне оголошення.', 1;
        IF EXISTS (SELECT 1 FROM dbo.[Returns] WHERE ListingId = @ListingId AND Status = N'Confirmed')
            THROW 51032, N'Річ уже повернуто.', 1;
        IF EXISTS (SELECT 1 FROM dbo.[Returns] WHERE ApplicationId = @ApplicationId)
            THROW 51033, N'Для цієї заявки запис повернення вже існує.', 1;

        INSERT dbo.[Returns](ApplicationId, ListingId, InitiatedByUserId)
        VALUES (@ApplicationId, @ListingId, @ActorUserId);
        SET @CreatedReturnId = CONVERT(INT, SCOPE_IDENTITY());
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_ConfirmReturn
    @ReturnId INT,
    @ActorUserId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        DECLARE @ListingId INT, @ApplicationId INT, @ApplicantId INT,
                @ReturnStatus NVARCHAR(12), @ApplicationStatus NVARCHAR(16), @ListingStatus NVARCHAR(12);

        SELECT @ListingId = l.ListingId, @ListingStatus = l.Status,
               @ApplicationId = a.ApplicationId, @ApplicantId = a.ApplicantId,
               @ApplicationStatus = a.Status, @ReturnStatus = r.Status
        FROM dbo.Listings AS l WITH (UPDLOCK, HOLDLOCK)
        INNER JOIN dbo.Applications AS a ON a.ListingId = l.ListingId
        INNER JOIN dbo.[Returns] AS r ON r.ApplicationId = a.ApplicationId
        WHERE r.ReturnId = @ReturnId;

        IF @ListingId IS NULL OR @ApplicantId <> @ActorUserId
            THROW 51040, N'Підтвердити отримання/передачу може лише заявник.', 1;
        IF @ReturnStatus <> N'Pending' OR @ApplicationStatus <> N'Accepted' OR @ListingStatus <> N'Active'
            THROW 51041, N'Це повернення неможливо підтвердити.', 1;
        IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserId = @ActorUserId AND IsBlocked = 0)
            THROW 51042, N'Заявник заблокований.', 1;

        UPDATE dbo.[Returns]
        SET Status = N'Confirmed', ConfirmedByUserId = @ActorUserId, ConfirmedAt = SYSUTCDATETIME()
        WHERE ReturnId = @ReturnId;

        UPDATE dbo.Listings
        SET Status = N'Closed', ClosedReason = N'Returned',
            ClosedAt = SYSUTCDATETIME(), UpdatedAt = SYSUTCDATETIME()
        WHERE ListingId = @ListingId;

        -- Скасувати інші незавершені запити на повернення цієї самої речі.
        UPDATE dbo.[Returns]
        SET Status = N'Cancelled'
        WHERE ListingId = @ListingId AND ReturnId <> @ReturnId AND Status = N'Pending';

        UPDATE dbo.Applications
        SET Status = CASE WHEN ApplicationId = @ApplicationId THEN N'Completed' ELSE N'Cancelled' END,
            IsActive = 0,
            CompletedAt = CASE WHEN ApplicationId = @ApplicationId THEN SYSUTCDATETIME() ELSE CompletedAt END
        WHERE ListingId = @ListingId AND IsActive = 1;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO

SELECT name AS ProcedureName FROM sys.procedures
WHERE schema_id = SCHEMA_ID(N'dbo')
ORDER BY name;
GO
