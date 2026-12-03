namespace LostFound.Data;

public static class AuthenticationRules
{
    public static bool IsCookieValid(UserAuthState? state, string? claimedRole, string? version)
    {
        if (state is null || state.IsBlocked || !state.EmailConfirmed || state.Role != claimedRole)
            return false;
        // Підтримка cookie, виданих до введення AuthVersion; після скидання
        // пароля значення збільшується й старий cookie більше не приймається.
        if (version is null) return state.Version == 1;
        return int.TryParse(version, out int actual) && actual == state.Version;
    }
}
