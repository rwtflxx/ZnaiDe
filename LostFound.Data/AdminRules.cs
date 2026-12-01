namespace LostFound.Data;

// Незалежні від SQL правила — зручно тестувати за допомогою xUnit.
public static class AdminRules
{
    public static bool CanBlockUser(int actorId, int targetId, string targetRole) =>
        actorId > 0 && targetId > 0 && actorId != targetId && targetRole == "User";

    public static bool IsValidCategoryName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 100;

    public static bool CanModerateListing(string? status, bool hide) =>
        hide ? status == "Active" : status == "Hidden";
}
