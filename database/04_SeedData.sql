-- ЗнайДе: 04 / Демонстраційні дані. Лише для локального курсового проєкту.
-- Паролі demo-акаунтів: Demo123! ; це ASP.NET Core Identity PasswordHasher V3.
-- НЕ розгортати тестові акаунти на публічному сервері.
USE [ZnaiDeDB];
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Name = N'Електроніка')
    INSERT dbo.Categories(Name) VALUES (N'Електроніка');
IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Name = N'Документи')
    INSERT dbo.Categories(Name) VALUES (N'Документи');
IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Name = N'Ключі')
    INSERT dbo.Categories(Name) VALUES (N'Ключі');
IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Name = N'Гаманці та сумки')
    INSERT dbo.Categories(Name) VALUES (N'Гаманці та сумки');
IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Name = N'Одяг та аксесуари')
    INSERT dbo.Categories(Name) VALUES (N'Одяг та аксесуари');
IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Name = N'Інше')
    INSERT dbo.Categories(Name) VALUES (N'Інше');

IF NOT EXISTS (SELECT 1 FROM dbo.Locations WHERE District = N'Центр' AND Name = N'Центральна частина міста')
    INSERT dbo.Locations(District, Name) VALUES (N'Центр', N'Центральна частина міста');
IF NOT EXISTS (SELECT 1 FROM dbo.Locations WHERE District = N'Дружба' AND Name = N'Район Дружба')
    INSERT dbo.Locations(District, Name) VALUES (N'Дружба', N'Район Дружба');
IF NOT EXISTS (SELECT 1 FROM dbo.Locations WHERE District = N'Східний' AND Name = N'Район Східний')
    INSERT dbo.Locations(District, Name) VALUES (N'Східний', N'Район Східний');
IF NOT EXISTS (SELECT 1 FROM dbo.Locations WHERE District = N'Сонячний' AND Name = N'Район Сонячний')
    INSERT dbo.Locations(District, Name) VALUES (N'Сонячний', N'Район Сонячний');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'admin@znaide.test')
    INSERT dbo.Users(DisplayName, Email, PasswordHash, Role)
    VALUES (N'Адміністратор (демо)', N'admin@znaide.test', N'AQAAAAIAAYagAAAAEPke6Tn9uhTpgRtfzHFFJJYCgdO8j8NMWZFCkdl/AMFy5yOpndWUEno5ZpOkqIMz5w==', N'Admin');
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'andrii@znaide.test')
    INSERT dbo.Users(DisplayName, Email, PasswordHash)
    VALUES (N'Андрій (демо)', N'andrii@znaide.test', N'AQAAAAIAAYagAAAAEA/OZtiKCw3H3rtagTAubM0bslvj9cRMG+SBQf8NWflbfExeZN53pFifeOTFxqO82w==');
IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'olena@znaide.test')
    INSERT dbo.Users(DisplayName, Email, PasswordHash)
    VALUES (N'Олена (демо)', N'olena@znaide.test', N'AQAAAAIAAYagAAAAEEkqhXGimHtI422rdrx+GGp9fSbP7pnHa3DZpy0T5K6PB72XcEdxLOXSuwebyyO38w==');

DECLARE @AndriiId INT = (SELECT UserId FROM dbo.Users WHERE Email = N'andrii@znaide.test');
DECLARE @OlenaId INT = (SELECT UserId FROM dbo.Users WHERE Email = N'olena@znaide.test');
DECLARE @Central INT = (SELECT LocationId FROM dbo.Locations WHERE District = N'Центр' AND Name = N'Центральна частина міста');
DECLARE @Friendship INT = (SELECT LocationId FROM dbo.Locations WHERE District = N'Дружба' AND Name = N'Район Дружба');
DECLARE @WalletCategory INT = (SELECT CategoryId FROM dbo.Categories WHERE Name = N'Гаманці та сумки');
DECLARE @ElectronicsCategory INT = (SELECT CategoryId FROM dbo.Categories WHERE Name = N'Електроніка');
DECLARE @KeysCategory INT = (SELECT CategoryId FROM dbo.Categories WHERE Name = N'Ключі');

IF NOT EXISTS (SELECT 1 FROM dbo.Listings WHERE AuthorId = @AndriiId AND Title = N'Чорний гаманець (демо)')
    INSERT dbo.Listings(AuthorId, CategoryId, LocationId, Type, Title, Description, PlaceDetails, EventDate)
    VALUES (@AndriiId, @WalletCategory, @Central, N'Found', N'Чорний гаманець (демо)',
            N'Знайдено чорний гаманець. Для перевірки потрібно назвати непублічні ознаки.',
            N'У центральній частині міста', '20261122');
IF NOT EXISTS (SELECT 1 FROM dbo.Listings WHERE AuthorId = @OlenaId AND Title = N'Білі бездротові навушники (демо)')
    INSERT dbo.Listings(AuthorId, CategoryId, LocationId, Type, Title, Description, PlaceDetails, EventDate)
    VALUES (@OlenaId, @ElectronicsCategory, @Friendship, N'Lost', N'Білі бездротові навушники (демо)',
            N'Загублено бездротові навушники у білому футлярі.', N'Приблизно біля зупинки', '20261121');
IF NOT EXISTS (SELECT 1 FROM dbo.Listings WHERE AuthorId = @AndriiId AND Title = N'Зв’язка ключів (демо)')
    INSERT dbo.Listings(AuthorId, CategoryId, LocationId, Type, Title, Description, EventDate)
    VALUES (@AndriiId, @KeysCategory, @Central, N'Found', N'Зв’язка ключів (демо)',
            N'Знайдено зв’язку ключів. Власник має описати брелок.', '20261123');

DECLARE @WalletId INT = (SELECT TOP (1) ListingId FROM dbo.Listings WHERE AuthorId = @AndriiId AND Title = N'Чорний гаманець (демо)' ORDER BY ListingId);
IF NOT EXISTS (SELECT 1 FROM dbo.Applications WHERE ListingId = @WalletId AND ApplicantId = @OlenaId)
    INSERT dbo.Applications(ListingId, ApplicantId, InitialText, Status, IsActive, ReviewedAt)
    VALUES (@WalletId, @OlenaId, N'Можливо, це мій гаманець. Можу уточнити вміст у чаті.', N'Accepted', 1, SYSUTCDATETIME());

COMMIT TRANSACTION;
GO

SELECT N'Users' AS TableName, COUNT(*) AS RowsCount FROM dbo.Users
UNION ALL SELECT N'Categories', COUNT(*) FROM dbo.Categories
UNION ALL SELECT N'Locations', COUNT(*) FROM dbo.Locations
UNION ALL SELECT N'Listings', COUNT(*) FROM dbo.Listings
UNION ALL SELECT N'Applications', COUNT(*) FROM dbo.Applications;
GO
