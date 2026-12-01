using System.Data;
using Microsoft.Data.SqlClient;

namespace LostFound.Data;

// Читання трьох обов'язкових звітів через ADO.NET. Доступ також перевіряється в БД.
public sealed class ReportsRepository
{
    private readonly string _connectionString;
    public ReportsRepository(string connectionString) => _connectionString = connectionString;

    public async Task<ReportsDashboard> GetAsync(int actorId, DateTime from, DateTime to)
    {
        if (actorId <= 0) throw new UnauthorizedAccessException();
        if (!ReportsRules.IsValidPeriod(from, to))
            throw new ArgumentOutOfRangeException(nameof(from), "Некоректний період звіту.");

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        // Перевіряємо реальну роль і блокування, а не лише роль у cookie браузера.
        const string adminSql = """
            SELECT COUNT(*) FROM dbo.Users
            WHERE UserId = @ActorId AND Role = N'Admin' AND IsBlocked = 0;
            """;
        await using (var command = new SqlCommand(adminSql, connection))
        {
            command.Parameters.Add("@ActorId", SqlDbType.Int).Value = actorId;
            if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 1)
                throw new UnauthorizedAccessException("Доступ до звітів має лише адміністратор.");
        }

        var result = new ReportsDashboard { DateFrom = from.Date, DateTo = to.Date };

        // Звіт 1: дата публікації + категорія + тип. Ураховуємо всі статуси.
        const string monthlySql = """
            SELECT YEAR(l.CreatedAt), MONTH(l.CreatedAt), c.Name, l.Type, COUNT(*)
            FROM dbo.Listings AS l
            JOIN dbo.Categories AS c ON c.CategoryId = l.CategoryId
            WHERE l.CreatedAt >= @DateFrom
              AND l.CreatedAt < DATEADD(DAY, 1, @DateTo)
            GROUP BY YEAR(l.CreatedAt), MONTH(l.CreatedAt), c.Name, l.Type
            ORDER BY YEAR(l.CreatedAt), MONTH(l.CreatedAt), c.Name, l.Type;
            """;
        await using (var command = new SqlCommand(monthlySql, connection))
        {
            AddPeriod(command, from, to);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.CategoriesByMonth.Add(new ReportsCategoryRow
                {
                    Year = reader.GetInt32(0), Month = reader.GetInt32(1),
                    CategoryName = reader.GetString(2), Type = reader.GetString(3),
                    Count = reader.GetInt32(4)
                });
            }
        }

        // Звіт 2: лише підтверджені повернення речей у Found-оголошеннях.
        // Вибірка визначається датою створення оголошення, а не датою повернення.
        const string returnsSql = """
            SELECT COUNT(DISTINCT l.ListingId),
                   AVG(CAST(DATEDIFF(MINUTE, l.CreatedAt, r.ConfirmedAt)
                       AS DECIMAL(18,2))) / 60.0
            FROM dbo.[Returns] AS r
            JOIN dbo.Listings AS l ON l.ListingId = r.ListingId
            WHERE r.Status = N'Confirmed' AND l.Type = N'Found'
              AND l.CreatedAt >= @DateFrom
              AND l.CreatedAt < DATEADD(DAY, 1, @DateTo);
            """;
        await using (var command = new SqlCommand(returnsSql, connection))
        {
            AddPeriod(command, from, to);
            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow);
            if (await reader.ReadAsync())
            {
                result.ConfirmedFoundReturns = reader.GetInt32(0);
                if (!reader.IsDBNull(1)) result.AverageHoursToReturn = reader.GetDecimal(1);
            }
        }

        // Звіт 3: район визначається з Locations, не за приблизною GPS-позначкою.
        const string districtsSql = """
            SELECT loc.District,
                   SUM(CASE WHEN l.Type = N'Lost' THEN 1 ELSE 0 END),
                   SUM(CASE WHEN l.Type = N'Found' THEN 1 ELSE 0 END)
            FROM dbo.Listings AS l
            JOIN dbo.Locations AS loc ON loc.LocationId = l.LocationId
            WHERE l.CreatedAt >= @DateFrom
              AND l.CreatedAt < DATEADD(DAY, 1, @DateTo)
            GROUP BY loc.District
            ORDER BY COUNT(*) DESC, loc.District;
            """;
        await using (var command = new SqlCommand(districtsSql, connection))
        {
            AddPeriod(command, from, to);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.Districts.Add(new ReportsDistrictRow
                {
                    District = reader.GetString(0),
                    Lost = reader.GetInt32(1), Found = reader.GetInt32(2)
                });
            }
        }

        return result;
    }

    private static void AddPeriod(SqlCommand command, DateTime from, DateTime to)
    {
        command.Parameters.Add("@DateFrom", SqlDbType.Date).Value = from.Date;
        command.Parameters.Add("@DateTo", SqlDbType.Date).Value = to.Date;
    }
}
