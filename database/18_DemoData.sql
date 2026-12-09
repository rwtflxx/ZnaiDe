-- ЗнайДе: 18 / Розширені демонстраційні дані (патч 38).
-- ЛИШЕ локальна навчальна БД. Не запускати на публічному сервері.
-- Демо-акаунти мають пароль Demo123!; адреси .test не є реальними.
-- Запустити одним блоком у SSMS, обравши ZnaiDeDB. Потрібні скрипти 01–05.
-- Додаємо історичні знімки станів напряму, не запускаємо email-розсилку.
-- Повторний запуск після успішного імпорту не створює дублікати.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() <> N'ZnaiDeDB'
    THROW 51380, N'Оберіть локальну базу ZnaiDeDB.', 1;

BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @LockResult INT;
    EXEC @LockResult = sys.sp_getapplock @Resource = N'ZnaiDe.Demo38',
        @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000;
    IF @LockResult < 0 THROW 51381, N'Не вдалося отримати блокування імпорту.', 1;

    DECLARE @People TABLE (N INT PRIMARY KEY, DisplayName NVARCHAR(100), Email NVARCHAR(255));
    INSERT @People VALUES
        (1, N'Марія', N'demo38-1@znaide.test'),
        (2, N'Олег', N'demo38-2@znaide.test'),
        (3, N'Ірина', N'demo38-3@znaide.test'),
        (4, N'Дмитро', N'demo38-4@znaide.test'),
        (5, N'Софія', N'demo38-5@znaide.test'),
        (6, N'Максим', N'demo38-6@znaide.test');
    DECLARE @Existing INT = (SELECT COUNT(*) FROM dbo.Users u JOIN @People p ON p.Email = u.Email);
    IF @Existing <> 0
    BEGIN
        IF @Existing = 6 AND NOT EXISTS (
            SELECT 1 FROM dbo.Users u JOIN @People p ON p.Email = u.Email
            WHERE (u.DisplayName <> p.DisplayName
                AND u.DisplayName <> CONCAT(p.DisplayName, N' (демо 38)'))
                OR u.Role <> N'User')
        BEGIN
            COMMIT TRANSACTION;
            PRINT N'Демо-акаунти вже існують. Повторний імпорт пропущено; наявні дані не змінено.';
            RETURN;
        END;
        THROW 51382, N'Конфлікт демо-акаунтів. Імпорт скасовано без змін.', 1;
    END;

    DECLARE @Items TABLE (N INT PRIMARY KEY, CategoryName NVARCHAR(100), Title NVARCHAR(150), Description NVARCHAR(2000));
    INSERT @Items VALUES
        (1, N'Електроніка', N'Чорний павербанк', N'Портативний акумулятор у чорному корпусі.'),
        (2, N'Документи', N'Папка з документами', N'Прозора папка, без публікації персональних даних.'),
        (3, N'Ключі', N'Ключі з брелоком', N'Зв’язка ключів, власник може описати брелок.'),
        (4, N'Гаманці та сумки', N'Синій рюкзак', N'Невеликий синій рюкзак з боковою кишенею.'),
        (5, N'Одяг та аксесуари', N'Сірий шарф', N'В’язаний сірий шарф.'),
        (6, N'Інше', N'Парасоля', N'Складна парасоля темного кольору.'),
        (7, N'Електроніка', N'Бездротові навушники', N'Навушники у компактному футлярі.'),
        (8, N'Документи', N'Обкладинка для документів', N'Темна обкладинка, без публікації особистих даних.'),
        (9, N'Ключі', N'Ключ від велосипеда', N'Невеликий металевий ключ.'),
        (10, N'Гаманці та сумки', N'Коричневий гаманець', N'Гаманець коричневого кольору.'),
        (11, N'Одяг та аксесуари', N'Рукавички', N'Пара теплих рукавичок.'),
        (12, N'Інше', N'Пляшка для води', N'Багаторазова пляшка з кришкою.');
    DECLARE @Places TABLE (N INT PRIMARY KEY, District NVARCHAR(100), Name NVARCHAR(150));
    INSERT @Places VALUES
        (1, N'Центр', N'Центральна частина міста'),
        (2, N'Дружба', N'Район Дружба'),
        (3, N'Східний', N'Район Східний'),
        (4, N'Сонячний', N'Район Сонячний');
    IF EXISTS (SELECT 1 FROM @Items i WHERE NOT EXISTS (
        SELECT 1 FROM dbo.Categories c WHERE c.Name = i.CategoryName AND c.IsActive = 1))
        OR EXISTS (SELECT 1 FROM @Places p WHERE NOT EXISTS (
        SELECT 1 FROM dbo.Locations l WHERE l.District = p.District AND l.Name = p.Name AND l.IsActive = 1))
        THROW 51383, N'Потрібні активні категорії та локації з 04_SeedData.sql. Наявні довідники не змінено.', 1;

    DECLARE @MonthStart DATE = DATEFROMPARTS(YEAR(SYSUTCDATETIME()), MONTH(SYSUTCDATETIME()), 1);
    DECLARE @FirstDate DATETIME2(0) = DATEADD(MONTH, -3, CAST(@MonthStart AS DATETIME2(0)));
    INSERT dbo.Users(DisplayName, Email, PasswordHash, Role, EmailConfirmed, CreatedAt)
    SELECT DisplayName, Email,
        N'AQAAAAIAAYagAAAAEA/OZtiKCw3H3rtagTAubM0bslvj9cRMG+SBQf8NWflbfExeZN53pFifeOTFxqO82w==',
        N'User', 1, DATEADD(DAY, -7, @FirstDate)
    FROM @People;

    DECLARE @i INT = 0;
    WHILE @i < 36
    BEGIN
        DECLARE @Group INT = @i / 12, @Slot INT = @i % 12, @State INT = @i % 6;
        DECLARE @Author INT, @Applicant INT, @Category INT, @Location INT;
        DECLARE @Title NVARCHAR(150), @Description NVARCHAR(2000), @District NVARCHAR(100);
        DECLARE @Created DATETIME2(0) = DATEADD(HOUR, 10, DATEADD(DAY, 3 + @Slot, DATEADD(MONTH, @Group, @FirstDate)));
        DECLARE @Returned BIT = CASE WHEN @State IN (0,2) THEN 1 ELSE 0 END;
        DECLARE @Type NVARCHAR(10) = CASE WHEN @State % 2 = 0 THEN N'Found' ELSE N'Lost' END;
        DECLARE @ApplicationStatus NVARCHAR(16) = CASE @State
            WHEN 0 THEN N'Completed' WHEN 2 THEN N'Completed' WHEN 4 THEN N'Accepted'
            WHEN 1 THEN N'Pending' WHEN 3 THEN N'Rejected' ELSE N'Cancelled' END;
        DECLARE @Confirmed DATETIME2(0) = DATEADD(HOUR, 24 + 12 * (@i % 5), @Created);
        DECLARE @Reviewed DATETIME2(0) = CASE WHEN @ApplicationStatus IN (N'Completed', N'Accepted', N'Rejected') THEN DATEADD(HOUR, 2, @Created) END;

        SELECT @Author = u.UserId FROM dbo.Users u JOIN @People p ON p.Email = u.Email WHERE p.N = @i % 6 + 1;
        SELECT @Applicant = u.UserId FROM dbo.Users u JOIN @People p ON p.Email = u.Email WHERE p.N = (@i + 1) % 6 + 1;
        SELECT @Category = c.CategoryId, @Title = i.Title, @Description = i.Description
        FROM @Items i JOIN dbo.Categories c ON c.Name = i.CategoryName WHERE i.N = (@Slot + @Group) % 12 + 1;
        SELECT @Location = l.LocationId, @District = p.District
        FROM @Places p JOIN dbo.Locations l ON l.District = p.District AND l.Name = p.Name
        WHERE p.N = CASE WHEN @i % 5 < 2 THEN 1 ELSE @i % 5 END;
        SET @Title = CONCAT(N'[Демо38-', RIGHT(CONCAT(N'0', @i + 1), 2), N'] ', @Title);
        SET @Description = CONCAT(CASE WHEN @Type = N'Found' THEN N'Знайдено. ' ELSE N'Загублено. ' END,
            @Description, N' Навчальне оголошення; не є реальною знахідкою.');

        INSERT dbo.Listings(AuthorId, CategoryId, LocationId, Type, Title, Description, PlaceDetails,
            EventDate, Status, ClosedReason, ClosedAt, CreatedAt, UpdatedAt)
        VALUES (@Author, @Category, @Location, @Type, @Title, @Description, @District,
            CAST(DATEADD(DAY, -1, @Created) AS DATE), CASE WHEN @Returned = 1 THEN N'Closed' ELSE N'Active' END,
            CASE WHEN @Returned = 1 THEN N'Returned' END, CASE WHEN @Returned = 1 THEN @Confirmed END,
            @Created, CASE WHEN @Returned = 1 THEN @Confirmed ELSE @Created END);
        DECLARE @ListingId INT = CONVERT(INT, SCOPE_IDENTITY());
        INSERT dbo.Applications(ListingId, ApplicantId, InitialText, Status, IsActive, CreatedAt, ReviewedAt, CompletedAt)
        VALUES (@ListingId, @Applicant, N'Вітаю! Можу уточнити ознаки речі. (демо)', @ApplicationStatus,
            CASE WHEN @ApplicationStatus IN (N'Pending', N'Accepted') THEN 1 ELSE 0 END,
            DATEADD(HOUR, 1, @Created), @Reviewed, CASE WHEN @Returned = 1 THEN @Confirmed END);
        DECLARE @ApplicationId INT = CONVERT(INT, SCOPE_IDENTITY());
        IF @ApplicationStatus IN (N'Accepted', N'Completed')
            INSERT dbo.Messages(ApplicationId, SenderId, Body, SentAt) VALUES
                (@ApplicationId, @Applicant, N'Вітаю! Можу описати непублічні ознаки речі.', DATEADD(HOUR, 3, @Created)),
                (@ApplicationId, @Author, N'Дякую, домовимося про зустріч у публічному місці.', DATEADD(HOUR, 4, @Created));
        IF @Returned = 1
            INSERT dbo.[Returns](ApplicationId, ListingId, InitiatedByUserId, ConfirmedByUserId, Status, InitiatedAt, ConfirmedAt)
            VALUES (@ApplicationId, @ListingId, @Author, @Applicant, N'Confirmed', DATEADD(HOUR, 6, @Created), @Confirmed);
        SET @i += 1;
    END;
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;

-- Контрольні підрахунки лише для нового набору, без попередніх даних.
SELECT l.Type, COUNT(*) AS ListingsCount
FROM dbo.Listings l JOIN dbo.Users u ON u.UserId = l.AuthorId
WHERE u.Email IN (SELECT Email FROM @People) GROUP BY l.Type;
SELECT a.Status, COUNT(*) AS ApplicationsCount
FROM dbo.Applications a JOIN dbo.Listings l ON l.ListingId = a.ListingId
JOIN dbo.Users u ON u.UserId = l.AuthorId WHERE u.Email IN (SELECT Email FROM @People) GROUP BY a.Status;
SELECT COUNT(*) AS ConfirmedReturns,
    AVG(CAST(DATEDIFF(MINUTE, l.CreatedAt, r.ConfirmedAt) AS DECIMAL(18,2))) / 60.0 AS AverageHours
FROM dbo.[Returns] r JOIN dbo.Listings l ON l.ListingId = r.ListingId
JOIN dbo.Users u ON u.UserId = l.AuthorId WHERE u.Email IN (SELECT Email FROM @People) AND r.Status = N'Confirmed';
