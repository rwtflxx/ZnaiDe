-- ZnaiDe / відновлення пароля. Без створення нових таблиць.
USE ZnaiDeDB;
GO
IF OBJECT_ID(N'dbo.Users', N'U') IS NULL THROW 52001, N'Таблицю Users не знайдено.', 1;
GO
IF COL_LENGTH(N'dbo.Users', N'ResetCodeProtected') IS NULL
    ALTER TABLE dbo.Users ADD ResetCodeProtected NVARCHAR(1024) NULL;
IF COL_LENGTH(N'dbo.Users', N'ResetCodeExpiresAt') IS NULL
    ALTER TABLE dbo.Users ADD ResetCodeExpiresAt DATETIME2(0) NULL;
IF COL_LENGTH(N'dbo.Users', N'ResetCodeSentAt') IS NULL
    ALTER TABLE dbo.Users ADD ResetCodeSentAt DATETIME2(0) NULL;
IF COL_LENGTH(N'dbo.Users', N'ResetCodeAttempts') IS NULL
    ALTER TABLE dbo.Users ADD ResetCodeAttempts INT NOT NULL CONSTRAINT DF_Users_ResetCodeAttempts DEFAULT (0);
IF COL_LENGTH(N'dbo.Users', N'AuthVersion') IS NULL
    ALTER TABLE dbo.Users ADD AuthVersion INT NOT NULL CONSTRAINT DF_Users_AuthVersion DEFAULT (1);
GO
SELECT COUNT(*) AS DboTableCount FROM sys.tables WHERE schema_id = SCHEMA_ID(N'dbo');
SELECT name FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.Users')
 AND name IN (N'ResetCodeProtected', N'ResetCodeExpiresAt', N'ResetCodeSentAt', N'ResetCodeAttempts', N'AuthVersion');
