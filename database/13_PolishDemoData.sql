-- Лише локальна навчальна БД. Оновлює тільки записи імпорту №38.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() <> N'ZnaiDeDB' THROW 51410, N'Оберіть ZnaiDeDB.', 1;
BEGIN TRY
    BEGIN TRANSACTION;
    UPDATE l
    SET Title = SUBSTRING(l.Title, 13, 150),
        Description = CONCAT(
            LEFT(l.Description, LEN(l.Description) - LEN(N' Навчальне оголошення; не є реальною знахідкою.')), N' ',
            CASE WHEN l.Type = N'Found' THEN N'Власника прошу описати особливі прикмети в приватному чаті. '
                 ELSE N'Якщо ви знайшли річ, будь ласка, напишіть через заявку. ' END,
            CASE loc.District WHEN N'Центр' THEN N'Подія сталася в центральній частині міста. '
                 WHEN N'Дружба' THEN N'Подія сталася в районі Дружба. '
                 WHEN N'Східний' THEN N'Подія сталася в районі Східний. '
                 WHEN N'Сонячний' THEN N'Подія сталася в районі Сонячний. ' ELSE N'' END,
            N'Навчальне оголошення; не є реальною знахідкою.')
    FROM dbo.Listings l
    JOIN dbo.Users u ON u.UserId = l.AuthorId
    JOIN dbo.Locations loc ON loc.LocationId = l.LocationId
    WHERE u.Email IN (N'demo38-1@znaide.test',N'demo38-2@znaide.test',N'demo38-3@znaide.test',
                      N'demo38-4@znaide.test',N'demo38-5@znaide.test',N'demo38-6@znaide.test')
      AND l.Title LIKE N'[[]Демо38-[0-9][0-9]] %'
      AND l.Description LIKE N'%Навчальне оголошення; не є реальною знахідкою.';
    DECLARE @Changed INT = @@ROWCOUNT;
    COMMIT TRANSACTION;
    SELECT @Changed AS UpdatedListings;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
