-- ЗнайДе: 03 / Індекси (редакція для повторного запуску в SSMS).
-- ЗБЕРІГАЄ точні визначення з оригінального 03_Indexes.sql.
-- CREATE INDEX виконується тільки якщо індекс відсутній.
-- Динамічний SQL застосований лише до фіксованих DDL-команд цього
-- інсталяційного файлу: щоб IntelliSense не трактував їх як повторне
-- створення вже наявних об'єктів. Користувацьких значень тут немає.
-- Скрипт не видаляє та не перебудовує наявні індекси.
USE [ZnaiDeDB];
GO

-- Required session options for filtered indexes.
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_Users_Email'
      AND object_id = OBJECT_ID(N'dbo.Users')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE UNIQUE INDEX UX_Users_Email ON dbo.Users(Email)';
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_Categories_Name'
      AND object_id = OBJECT_ID(N'dbo.Categories')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE UNIQUE INDEX UX_Categories_Name ON dbo.Categories(Name)';
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_Locations_DistrictName'
      AND object_id = OBJECT_ID(N'dbo.Locations')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE UNIQUE INDEX UX_Locations_DistrictName ON dbo.Locations(District, Name)';
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Listings_Public'
      AND object_id = OBJECT_ID(N'dbo.Listings')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE INDEX IX_Listings_Public ON dbo.Listings(Status, Type, CreatedAt DESC) INCLUDE (Title, CategoryId, LocationId, EventDate)';
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Listings_Filter'
      AND object_id = OBJECT_ID(N'dbo.Listings')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE INDEX IX_Listings_Filter ON dbo.Listings(CategoryId, LocationId, EventDate DESC)';
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Listings_Author'
      AND object_id = OBJECT_ID(N'dbo.Listings')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE INDEX IX_Listings_Author ON dbo.Listings(AuthorId, CreatedAt DESC)';
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_ListingPhotos_Primary'
      AND object_id = OBJECT_ID(N'dbo.ListingPhotos')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE UNIQUE INDEX UX_ListingPhotos_Primary ON dbo.ListingPhotos(ListingId) WHERE IsPrimary = 1';
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_ListingPhotos_StorageKey'
      AND object_id = OBJECT_ID(N'dbo.ListingPhotos')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE UNIQUE INDEX UX_ListingPhotos_StorageKey ON dbo.ListingPhotos(StorageKey)';
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_Applications_OneActive'
      AND object_id = OBJECT_ID(N'dbo.Applications')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE UNIQUE INDEX UX_Applications_OneActive ON dbo.Applications(ListingId, ApplicantId) WHERE IsActive = 1';
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Applications_ByListing'
      AND object_id = OBJECT_ID(N'dbo.Applications')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE INDEX IX_Applications_ByListing ON dbo.Applications(ListingId, CreatedAt DESC)';
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Applications_ByApplicant'
      AND object_id = OBJECT_ID(N'dbo.Applications')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE INDEX IX_Applications_ByApplicant ON dbo.Applications(ApplicantId, CreatedAt DESC)';
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Messages_ByApplication'
      AND object_id = OBJECT_ID(N'dbo.Messages')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE INDEX IX_Messages_ByApplication ON dbo.Messages(ApplicationId, SentAt, MessageId)';
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_MessageAttachments_StorageKey'
      AND object_id = OBJECT_ID(N'dbo.MessageAttachments')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE UNIQUE INDEX UX_MessageAttachments_StorageKey ON dbo.MessageAttachments(StorageKey)';
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_MessageAttachments_ByMessage'
      AND object_id = OBJECT_ID(N'dbo.MessageAttachments')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE INDEX IX_MessageAttachments_ByMessage ON dbo.MessageAttachments(MessageId)';
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_Returns_OneConfirmedPerListing'
      AND object_id = OBJECT_ID(N'dbo.[Returns]')
)
BEGIN
    EXEC sys.sp_executesql N'CREATE UNIQUE INDEX UX_Returns_OneConfirmedPerListing ON dbo.[Returns](ListingId) WHERE Status = N''Confirmed''';
END;
GO

-- Перевірка кількості наших індексів (лише читання)
SELECT COUNT(*) AS ZnaiDeIndexesFound
FROM sys.indexes AS i
WHERE i.name IN (
    N'UX_Users_Email',
    N'UX_Categories_Name',
    N'UX_Locations_DistrictName',
    N'IX_Listings_Public',
    N'IX_Listings_Filter',
    N'IX_Listings_Author',
    N'UX_ListingPhotos_Primary',
    N'UX_ListingPhotos_StorageKey',
    N'UX_Applications_OneActive',
    N'IX_Applications_ByListing',
    N'IX_Applications_ByApplicant',
    N'IX_Messages_ByApplication',
    N'UX_MessageAttachments_StorageKey',
    N'IX_MessageAttachments_ByMessage',
    N'UX_Returns_OneConfirmedPerListing'
);
GO
