-- ЗнайДе №10: проста модерація скарг, без десятої таблиці.
-- Зробіть резервну копію ZnaiDeDB. Запустіть у SSMS після №16.
USE [ZnaiDeDB];
GO
IF OBJECT_ID(N'dbo.Listings', N'U') IS NULL
    THROW 51050, N'Спочатку створіть таблиці ZnaiDeDB.', 1;
GO
IF COL_LENGTH('dbo.Listings', 'ReportStatus') IS NULL
    ALTER TABLE dbo.Listings ADD ReportStatus NVARCHAR(12) NOT NULL
        CONSTRAINT DF_Listings_ReportStatus DEFAULT N'None';
IF COL_LENGTH('dbo.Listings', 'ReportReason') IS NULL
    ALTER TABLE dbo.Listings ADD ReportReason NVARCHAR(24) NULL;
IF COL_LENGTH('dbo.Listings', 'ReportNote') IS NULL
    ALTER TABLE dbo.Listings ADD ReportNote NVARCHAR(500) NULL;
IF COL_LENGTH('dbo.Listings', 'ReportedById') IS NULL
    ALTER TABLE dbo.Listings ADD ReportedById INT NULL;
IF COL_LENGTH('dbo.Listings', 'ReportedAt') IS NULL
    ALTER TABLE dbo.Listings ADD ReportedAt DATETIME2(0) NULL;
IF COL_LENGTH('dbo.Listings', 'ReportReviewedById') IS NULL
    ALTER TABLE dbo.Listings ADD ReportReviewedById INT NULL;
IF COL_LENGTH('dbo.Listings', 'ReportReviewedAt') IS NULL
    ALTER TABLE dbo.Listings ADD ReportReviewedAt DATETIME2(0) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Listings_ReportedBy'
               AND parent_object_id = OBJECT_ID(N'dbo.Listings'))
    ALTER TABLE dbo.Listings ADD CONSTRAINT FK_Listings_ReportedBy
        FOREIGN KEY (ReportedById) REFERENCES dbo.Users(UserId);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Listings_ReportReviewedBy'
               AND parent_object_id = OBJECT_ID(N'dbo.Listings'))
    ALTER TABLE dbo.Listings ADD CONSTRAINT FK_Listings_ReportReviewedBy
        FOREIGN KEY (ReportReviewedById) REFERENCES dbo.Users(UserId);
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Listings_ReportStatus'
               AND parent_object_id = OBJECT_ID(N'dbo.Listings'))
    ALTER TABLE dbo.Listings ADD CONSTRAINT CK_Listings_ReportStatus
        CHECK (ReportStatus IN (N'None', N'Pending', N'Dismissed', N'Actioned'));
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Listings_ReportReason'
               AND parent_object_id = OBJECT_ID(N'dbo.Listings'))
    ALTER TABLE dbo.Listings ADD CONSTRAINT CK_Listings_ReportReason
        CHECK (ReportReason IS NULL OR ReportReason IN (N'Spam', N'Fraud', N'Abuse', N'Other'));
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Listings_ReportFields'
               AND parent_object_id = OBJECT_ID(N'dbo.Listings'))
    ALTER TABLE dbo.Listings ADD CONSTRAINT CK_Listings_ReportFields CHECK (
        (ReportStatus = N'None' AND ReportReason IS NULL AND ReportNote IS NULL
            AND ReportedById IS NULL AND ReportedAt IS NULL
            AND ReportReviewedById IS NULL AND ReportReviewedAt IS NULL)
        OR (ReportStatus = N'Pending' AND ReportReason IS NOT NULL
            AND ReportedById IS NOT NULL AND ReportedAt IS NOT NULL
            AND ReportReviewedById IS NULL AND ReportReviewedAt IS NULL)
        OR (ReportStatus IN (N'Dismissed', N'Actioned') AND ReportReason IS NOT NULL
            AND ReportedById IS NOT NULL AND ReportedAt IS NOT NULL
            AND ReportReviewedById IS NOT NULL AND ReportReviewedAt IS NOT NULL)
    );
GO
SELECT
    (SELECT COUNT(*) FROM sys.tables WHERE schema_id = SCHEMA_ID(N'dbo')) AS DboTableCount,
    (SELECT COUNT(*) FROM sys.columns
     WHERE object_id = OBJECT_ID(N'dbo.Listings')
       AND name IN (N'ReportStatus', N'ReportReason', N'ReportNote', N'ReportedById',
                    N'ReportedAt', N'ReportReviewedById', N'ReportReviewedAt')) AS ReportColumnsCount;
GO
