namespace LostFound.Data;

public static class ReportsRules
{
    // Обмежуємо запит розумним періодом, щоб не будувати необмежені важкі звіти.
    public static bool IsValidPeriod(DateTime from, DateTime to) =>
        from.Date <= to.Date &&
        from.Year >= 2000 &&
        to.Year <= 2100 &&
        (to.Date - from.Date).TotalDays <= 3660;

    public static decimal Percentage(int part, int total)
    {
        if (total <= 0 || part <= 0) return 0m;
        return Math.Round(Math.Min(part, total) * 100m / total, 2, MidpointRounding.AwayFromZero);
    }

    // Ширина стовпчика діаграми у відсотках від максимального значення.
    public static int BarPercent(int value, int maximum)
    {
        if (value <= 0 || maximum <= 0) return 0;
        return Math.Clamp((int)Math.Round((decimal)value * 100 / maximum), 1, 100);
    }
}
