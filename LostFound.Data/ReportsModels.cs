namespace LostFound.Data;

// Дані трьох звітів. Усі звіти використовують однаковий період створення оголошень.
public sealed class ReportsDashboard
{
    public DateTime DateFrom { get; set; }
    public DateTime DateTo { get; set; }
    public List<ReportsCategoryRow> CategoriesByMonth { get; } = new();
    public List<ReportsDistrictRow> Districts { get; } = new();
    public int ConfirmedFoundReturns { get; set; }
    public decimal? AverageHoursToReturn { get; set; }

    public int TotalListings => CategoriesByMonth.Sum(x => x.Count);
    public int FoundListings => CategoriesByMonth.Where(x => x.Type == "Found").Sum(x => x.Count);
    public int LostListings => CategoriesByMonth.Where(x => x.Type == "Lost").Sum(x => x.Count);
    public decimal FoundReturnRate => ReportsRules.Percentage(ConfirmedFoundReturns, FoundListings);

    public List<ReportsMonthTotals> Months => CategoriesByMonth
        .GroupBy(x => new { x.Year, x.Month })
        .OrderBy(x => x.Key.Year).ThenBy(x => x.Key.Month)
        .Select(group => new ReportsMonthTotals
        {
            Year = group.Key.Year,
            Month = group.Key.Month,
            Lost = group.Where(x => x.Type == "Lost").Sum(x => x.Count),
            Found = group.Where(x => x.Type == "Found").Sum(x => x.Count)
        }).ToList();
}

public sealed class ReportsCategoryRow
{
    public int Year { get; set; }
    public int Month { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public int Count { get; set; }
    public string YearMonth => $"{Year:0000}-{Month:00}";
}

public sealed class ReportsMonthTotals
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int Lost { get; set; }
    public int Found { get; set; }
    public int Total => Lost + Found;
    public string YearMonth => $"{Year:0000}-{Month:00}";
}

public sealed class ReportsDistrictRow
{
    public string District { get; set; } = string.Empty;
    public int Lost { get; set; }
    public int Found { get; set; }
    public int Total => Lost + Found;
}
