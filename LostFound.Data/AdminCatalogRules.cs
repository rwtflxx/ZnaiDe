namespace LostFound.Data;

// Довідники: перевірки можна запускати без SQL Server.
public static class AdminCatalogRules
{
    public static bool ValidCategoryName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 100;

    public static bool ValidLocation(string? district, string? name) =>
        !string.IsNullOrWhiteSpace(district) && district.Trim().Length <= 100 &&
        !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 150;

    // Видалення довідника = деактивація, а не фізичне DELETE із пов'язаних таблиць.
    public static bool CanDeactivate(int activeListingCount) => activeListingCount == 0;
    // Перейменування використаної локації спотворило б історичні записи.
    public static bool CanRenameLocation(int totalListingCount) => totalListingCount == 0;
}
