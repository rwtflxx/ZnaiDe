-- ЗнайДе: перевірка справжнього стану БД (тільки SELECT; жодних змін)
USE [ZnaiDeDB];
GO
DECLARE @ExpectedIndexes TABLE (TableName NVARCHAR(256), IndexName SYSNAME);
INSERT INTO @ExpectedIndexes(TableName, IndexName) VALUES
    (N'dbo.Users', N'UX_Users_Email'),
    (N'dbo.Categories', N'UX_Categories_Name'),
    (N'dbo.Locations', N'UX_Locations_DistrictName'),
    (N'dbo.Listings', N'IX_Listings_Public'),
    (N'dbo.Listings', N'IX_Listings_Filter'),
    (N'dbo.Listings', N'IX_Listings_Author'),
    (N'dbo.ListingPhotos', N'UX_ListingPhotos_Primary'),
    (N'dbo.ListingPhotos', N'UX_ListingPhotos_StorageKey'),
    (N'dbo.Applications', N'UX_Applications_OneActive'),
    (N'dbo.Applications', N'IX_Applications_ByListing'),
    (N'dbo.Applications', N'IX_Applications_ByApplicant'),
    (N'dbo.Messages', N'IX_Messages_ByApplication'),
    (N'dbo.MessageAttachments', N'UX_MessageAttachments_StorageKey'),
    (N'dbo.MessageAttachments', N'IX_MessageAttachments_ByMessage'),
    (N'dbo.[Returns]', N'UX_Returns_OneConfirmedPerListing');

SELECT e.TableName, e.IndexName,
    CASE WHEN i.index_id IS NOT NULL THEN N'OK' ELSE N'MISSING' END AS Result
FROM @ExpectedIndexes AS e
LEFT JOIN sys.indexes AS i
  ON i.object_id = OBJECT_ID(e.TableName)
 AND i.name = e.IndexName
ORDER BY e.TableName, e.IndexName;
GO

SELECT N'usp_CreateListingWithPhoto' AS ProcedureName,
       OBJECT_ID(N'dbo.usp_CreateListingWithPhoto', N'P') AS ProcedureId,
       CASE WHEN OBJECT_ID(N'dbo.usp_CreateListingWithPhoto', N'P') IS NOT NULL
            THEN N'OK' ELSE N'MISSING' END AS Result;
GO
