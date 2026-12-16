-- ЗнайДе: редагування особистого профілю без нових таблиць.
-- У SSMS спочатку створіть резервну копію ZnaiDeDB.
USE [ZnaiDeDB];
GO
IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
    THROW 52016, N'Таблиця Users не знайдена.', 1;
GO
IF COL_LENGTH(N'dbo.Users', N'Phone') IS NULL
    ALTER TABLE dbo.Users ADD Phone NVARCHAR(25) NULL;
IF COL_LENGTH(N'dbo.Users', N'AvatarData') IS NULL
    ALTER TABLE dbo.Users ADD AvatarData VARBINARY(MAX) NULL;
IF COL_LENGTH(N'dbo.Users', N'AvatarContentType') IS NULL
    ALTER TABLE dbo.Users ADD AvatarContentType NVARCHAR(20) NULL;
GO
SELECT COUNT(*) AS DboTableCount FROM sys.tables WHERE schema_id = SCHEMA_ID(N'dbo');
SELECT name FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Users')
  AND name IN (N'Phone', N'AvatarData', N'AvatarContentType');
