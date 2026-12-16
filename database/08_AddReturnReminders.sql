-- ZnaiDe: стани доставки нагадувань про повернення без нових таблиць.
USE ZnaiDeDB;
GO
IF OBJECT_ID(N'dbo.[Returns]', N'U') IS NULL THROW 52002, N'Таблицю Returns не знайдено.', 1;
GO
IF COL_LENGTH(N'dbo.[Returns]', N'NoticeClaimedAt') IS NULL ALTER TABLE dbo.[Returns] ADD NoticeClaimedAt DATETIME2(0) NULL;
IF COL_LENGTH(N'dbo.[Returns]', N'NoticeSentAt') IS NULL ALTER TABLE dbo.[Returns] ADD NoticeSentAt DATETIME2(0) NULL;
IF COL_LENGTH(N'dbo.[Returns]', N'Reminder24ClaimedAt') IS NULL ALTER TABLE dbo.[Returns] ADD Reminder24ClaimedAt DATETIME2(0) NULL;
IF COL_LENGTH(N'dbo.[Returns]', N'Reminder24SentAt') IS NULL ALTER TABLE dbo.[Returns] ADD Reminder24SentAt DATETIME2(0) NULL;
IF COL_LENGTH(N'dbo.[Returns]', N'Reminder72ClaimedAt') IS NULL ALTER TABLE dbo.[Returns] ADD Reminder72ClaimedAt DATETIME2(0) NULL;
IF COL_LENGTH(N'dbo.[Returns]', N'Reminder72SentAt') IS NULL ALTER TABLE dbo.[Returns] ADD Reminder72SentAt DATETIME2(0) NULL;
GO
SELECT COUNT(*) AS DboTableCount FROM sys.tables WHERE schema_id = SCHEMA_ID(N'dbo');
