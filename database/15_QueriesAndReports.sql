-- ЗнайДе: 15 / Навчальні SQL-запити (пошук + 3 звіти).
-- У C# всі параметри передаватимуться через SqlCommand.Parameters, не конкатенацією SQL.
USE [ZnaiDeDB];
GO

-- A. Каталог: демонстраційні параметри, установи за потреби.
DECLARE @SearchText NVARCHAR(150) = NULL;
DECLARE @Type NVARCHAR(10) = NULL;
DECLARE @CategoryId INT = NULL;
DECLARE @LocationId INT = NULL;
DECLARE @DateFrom DATE = NULL;
DECLARE @DateTo DATE = NULL;
DECLARE @Page INT = 1;
DECLARE @PageSize INT = 20;

SELECT l.ListingId, l.Type, l.Title, l.EventDate, l.CreatedAt,
       c.Name AS Category, loc.District, loc.Name AS Location,
       u.DisplayName AS AuthorName, l.Latitude, l.Longitude
FROM dbo.Listings AS l
INNER JOIN dbo.Categories AS c ON c.CategoryId = l.CategoryId
INNER JOIN dbo.Locations AS loc ON loc.LocationId = l.LocationId
INNER JOIN dbo.Users AS u ON u.UserId = l.AuthorId
WHERE l.Status = N'Active'
  AND (@Type IS NULL OR l.Type = @Type)
  AND (@CategoryId IS NULL OR l.CategoryId = @CategoryId)
  AND (@LocationId IS NULL OR l.LocationId = @LocationId)
  AND (@DateFrom IS NULL OR l.EventDate >= @DateFrom)
  AND (@DateTo IS NULL OR l.EventDate <= @DateTo)
  AND (@SearchText IS NULL OR l.Title LIKE N'%' + @SearchText + N'%'
           OR l.Description LIKE N'%' + @SearchText + N'%')
ORDER BY l.CreatedAt DESC, l.ListingId DESC
OFFSET ((@Page-1)*@PageSize) ROWS FETCH NEXT @PageSize ROWS ONLY;
GO

-- Б. Звіт 1: кількість оголошень за місяцями, категоріями та типами.
SELECT YEAR(l.CreatedAt) AS [Year], MONTH(l.CreatedAt) AS [Month],
       c.Name AS Category, l.Type, COUNT(*) AS ListingsCount
FROM dbo.Listings AS l
JOIN dbo.Categories AS c ON c.CategoryId = l.CategoryId
GROUP BY YEAR(l.CreatedAt), MONTH(l.CreatedAt), c.Name, l.Type
ORDER BY [Year] DESC, [Month] DESC, Category, l.Type;
GO

-- В. Звіт 2: повернення ЗНАЙДЕНИХ речей.
-- Відсоток: число Found-оголошень з підтвердженим поверненням / усі Found-оголошення.
-- Середній час: від дати публікації Found-оголошення до підтвердження (у годинах).
WITH FoundTotals AS (
    SELECT COUNT(*) AS FoundCount FROM dbo.Listings WHERE Type = N'Found'
), SuccessfulReturns AS (
    SELECT COUNT(*) AS ReturnedCount,
           AVG(CAST(DATEDIFF(HOUR, l.CreatedAt, r.ConfirmedAt) AS DECIMAL(18,2))) AS AvgHoursToReturn
    FROM dbo.[Returns] AS r
    INNER JOIN dbo.Listings AS l ON l.ListingId = r.ListingId
    WHERE r.Status = N'Confirmed' AND l.Type = N'Found'
)
SELECT ft.FoundCount, sr.ReturnedCount,
       CAST(CASE WHEN ft.FoundCount = 0 THEN 0 ELSE 100.0*sr.ReturnedCount/ft.FoundCount END AS DECIMAL(6,2)) AS ReturnRatePct,
       sr.AvgHoursToReturn
FROM FoundTotals AS ft CROSS JOIN SuccessfulReturns AS sr;
GO

-- Г. Звіт 3: оголошення за районами (окремо Lost та Found).
SELECT loc.District,
       SUM(CASE WHEN l.Type = N'Lost' THEN 1 ELSE 0 END) AS LostCount,
       SUM(CASE WHEN l.Type = N'Found' THEN 1 ELSE 0 END) AS FoundCount,
       COUNT(*) AS TotalCount
FROM dbo.Listings AS l
INNER JOIN dbo.Locations AS loc ON loc.LocationId = l.LocationId
GROUP BY loc.District
ORDER BY TotalCount DESC, loc.District;
GO
