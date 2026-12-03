using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using LostFound.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;

namespace ZnaiDe.Web.Services;

/// <summary>
/// Short-lived, protected registration ticket. Completing email confirmation from
/// a different browser can confirm the address, but cannot automatically sign in.
/// </summary>
public sealed class RegistrationSession
{
    private const string CookieName = "ZnaiDe.Registration";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private readonly IDataProtector _protector;

    public RegistrationSession(IDataProtectionProvider protectionProvider)
    {
        _protector = protectionProvider.CreateProtector("ZnaiDe.Registration.AutoSignIn.v1");
    }

    public void Start(HttpContext context, int userId)
    {
        var expiresAt = DateTimeOffset.UtcNow.Add(Lifetime);
        string payload = userId.ToString(CultureInfo.InvariantCulture)
            + "|" + expiresAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        string value = _protector.Protect(payload);

        context.Response.Cookies.Append(CookieName, value, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = "/Account",
            Expires = expiresAt,
            IsEssential = true
        });
    }

    public bool Matches(HttpContext context, int userId)
    {
        if (!context.Request.Cookies.TryGetValue(CookieName, out var value) ||
            string.IsNullOrWhiteSpace(value)) return false;

        try
        {
            string[] parts = _protector.Unprotect(value).Split('|');
            if (parts.Length != 2 ||
                !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int id) ||
                !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long until))
                return false;

            return id == userId && DateTimeOffset.UtcNow.ToUnixTimeSeconds() <= until;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    public void Clear(HttpContext context)
    {
        context.Response.Cookies.Delete(CookieName, new CookieOptions
        {
            Secure = true,
            Path = "/Account"
        });
    }

    public static Task SignInAsync(HttpContext context, UserAccount user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
            new("ZnaiDe.AuthVersion", user.AuthVersion.ToString(CultureInfo.InvariantCulture))
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));
    }
}
