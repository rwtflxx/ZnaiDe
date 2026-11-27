-- НЕОБОВ'ЯЗКОВИЙ СКРИПТ. Лише для локального демонстраційного оголошення.
-- Приблизна навчальна позначка в центрі Тернополя, а не реальна знахідка.
USE [ZnaiDeDB];
GO
UPDATE dbo.Listings
SET Latitude = 49.553600,
    Longitude = 25.594800,
    UpdatedAt = SYSUTCDATETIME()
WHERE Title = N'Чорний гаманець (демо)'
  AND Type = N'Found'
  AND Latitude IS NULL AND Longitude IS NULL;
GO
SELECT ListingId, Title, Latitude, Longitude
FROM dbo.Listings
WHERE Title = N'Чорний гаманець (демо)';
GO
