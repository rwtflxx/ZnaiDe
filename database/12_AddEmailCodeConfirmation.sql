-- ЗнайДе: підтвердження email шестизначним кодом.
-- Рівно 9 таблиць: розширюємо тільки Users.
-- Зробіть резервну копію ZnaiDeDB і запустіть в SSMS ДО запуску оновленого сайту.
USE [ZnaiDeDB];
GO
SET XACT_ABORT ON;
GO
IF COL_LENGTH(N'dbo.Users', N'EmailConfirmed') IS NULL
BEGIN
    -- Для наявних акаунтів зберігаємо доступ. Нові реєстрації явно задають 0.
    ALTER TABLE dbo.Users ADD EmailConfirmed BIT NOT NULL
        CONSTRAINT DF_Users_EmailConfirmed DEFAULT (1);
END;
GO
IF COL_LENGTH(N'dbo.Users', N'EmailCodeProtected') IS NULL
    ALTER TABLE dbo.Users ADD EmailCodeProtected NVARCHAR(1024) NULL;
GO
IF COL_LENGTH(N'dbo.Users', N'EmailCodeExpiresAt') IS NULL
    ALTER TABLE dbo.Users ADD EmailCodeExpiresAt DATETIME2(0) NULL;
GO
IF COL_LENGTH(N'dbo.Users', N'EmailCodeSentAt') IS NULL
    ALTER TABLE dbo.Users ADD EmailCodeSentAt DATETIME2(0) NULL;
GO
IF COL_LENGTH(N'dbo.Users', N'EmailCodeAttempts') IS NULL
    ALTER TABLE dbo.Users ADD EmailCodeAttempts INT NOT NULL
        CONSTRAINT DF_Users_EmailCodeAttempts DEFAULT (0);
GO
SELECT COUNT(*) AS DboTableCount FROM sys.tables
WHERE schema_id = SCHEMA_ID(N'dbo');
SELECT COUNT(*) AS UsersTotal,
       SUM(CASE WHEN EmailConfirmed = 1 THEN 1 ELSE 0 END) AS Confirmed
FROM dbo.Users;
GO
