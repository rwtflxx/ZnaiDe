-- ЗнайДе: 07 / Діагностика після запуску файлів 01–05.
USE [ZnaiDeDB];
GO
SELECT DB_NAME() AS DatabaseName, COUNT(*) AS DboTableCount
FROM sys.tables WHERE schema_id = SCHEMA_ID(N'dbo');
GO
SELECT name AS TableName FROM sys.tables
WHERE schema_id = SCHEMA_ID(N'dbo') ORDER BY name;
GO
SELECT name AS StoredProcedureName FROM sys.procedures
WHERE schema_id = SCHEMA_ID(N'dbo') ORDER BY name;
GO
SELECT N'Users' AS Entity, COUNT(*) AS [Count] FROM dbo.Users
UNION ALL SELECT N'Categories', COUNT(*) FROM dbo.Categories
UNION ALL SELECT N'Locations', COUNT(*) FROM dbo.Locations
UNION ALL SELECT N'Listings', COUNT(*) FROM dbo.Listings
UNION ALL SELECT N'Applications', COUNT(*) FROM dbo.Applications;
GO
SELECT l.ListingId, l.Title, l.Type, l.Status, c.Name AS Category, loc.District
FROM dbo.Listings AS l
JOIN dbo.Categories AS c ON c.CategoryId = l.CategoryId
JOIN dbo.Locations AS loc ON loc.LocationId = l.LocationId
ORDER BY l.ListingId;
GO
