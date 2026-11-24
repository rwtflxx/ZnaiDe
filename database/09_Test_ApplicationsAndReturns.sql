-- ЗнайДе — тест чотирьох збережених процедур без збереження змін.
-- Перевіряє: подання заявки -> прийняття -> ініціювання повернення -> підтвердження.
-- Працює з локальними демоданими 04_SeedData.sql.
-- Наприкінці виконує ROLLBACK — базові демодані зберігаються.
USE [ZnaiDeDB];
GO

DECLARE @AuthorId INT = (
    SELECT UserId FROM dbo.Users WHERE Email = N'andrii@znaide.test'
);
DECLARE @ApplicantId INT = (
    SELECT UserId FROM dbo.Users WHERE Email = N'olena@znaide.test'
);
DECLARE @ListingId INT = (
    SELECT TOP (1) ListingId
    FROM dbo.Listings
    WHERE AuthorId = @AuthorId AND Title = N'Зв’язка ключів (демо)'
    ORDER BY ListingId
);
DECLARE @ApplicationId INT;
DECLARE @ReturnId INT;

-- Перевіряємо умови до тесту.
IF @AuthorId IS NULL OR @ApplicantId IS NULL OR @ListingId IS NULL
    THROW 51100, N'Не знайдено демонстраційних користувачів або оголошення про ключі.', 1;
IF NOT EXISTS (SELECT 1 FROM dbo.Listings WHERE ListingId = @ListingId AND Status = N'Active')
    THROW 51101, N'Оголошення про ключі вже неактивне. Тест зупинено.', 1;
IF EXISTS (
    SELECT 1 FROM dbo.Applications
    WHERE ListingId = @ListingId AND ApplicantId = @ApplicantId AND IsActive = 1
)
    THROW 51102, N'Для цього оголошення вже є активна заявка від Олени.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    -- 1. Олена подає заявку на знайдені Андрієм ключі.
    EXEC dbo.usp_SubmitApplication
        @ListingId = @ListingId,
        @ApplicantId = @ApplicantId,
        @InitialText = N'Це можуть бути мої ключі. Можу описати брелок.',
        @CreatedApplicationId = @ApplicationId OUTPUT;

    -- 2. Андрій приймає заявку (це відкриє чат у майбутньому сайті).
    EXEC dbo.usp_DecideApplication
        @ApplicationId = @ApplicationId,
        @ActorUserId = @AuthorId,
        @Decision = N'Accepted';

    -- 3. Андрій ініціює підтвердження повернення ключів.
    EXEC dbo.usp_InitiateReturn
        @ApplicationId = @ApplicationId,
        @ActorUserId = @AuthorId,
        @CreatedReturnId = @ReturnId OUTPUT;

    -- 4. Олена підтверджує повернення.
    EXEC dbo.usp_ConfirmReturn
        @ReturnId = @ReturnId,
        @ActorUserId = @ApplicantId;

    -- Результат усередині транзакції: Completed / Closed / Confirmed.
    SELECT
        N'ДО ROLLBACK' AS TestStage,
        a.ApplicationId,
        a.Status AS ApplicationStatus,
        l.Status AS ListingStatus,
        l.ClosedReason,
        r.ReturnId,
        r.Status AS ReturnStatus
    FROM dbo.Applications AS a
    JOIN dbo.Listings AS l ON l.ListingId = a.ListingId
    JOIN dbo.[Returns] AS r ON r.ApplicationId = a.ApplicationId
    WHERE a.ApplicationId = @ApplicationId AND r.ReturnId = @ReturnId;

    -- Не зберігаємо тимчасову заявку й повернення у базі.
    ROLLBACK TRANSACTION;

    -- Після відкату записів тесту немає, оголошення знову Active.
    SELECT
        N'ПІСЛЯ ROLLBACK' AS TestStage,
        (SELECT Status FROM dbo.Listings WHERE ListingId = @ListingId) AS ListingStatus,
        (SELECT COUNT(*) FROM dbo.Applications WHERE ApplicationId = @ApplicationId) AS TestApplicationsLeft,
        (SELECT COUNT(*) FROM dbo.[Returns] WHERE ReturnId = @ReturnId) AS TestReturnsLeft;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    SELECT ERROR_NUMBER() AS ErrorNumber,
           ERROR_MESSAGE() AS ErrorMessage,
           N'Тест перервано, незавершені зміни скасовано.' AS TestStatus;
END CATCH;
GO
