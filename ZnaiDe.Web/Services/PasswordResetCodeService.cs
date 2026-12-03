using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using LostFound.Data;
using Microsoft.AspNetCore.DataProtection;

namespace ZnaiDe.Web.Services;

// Окреме призначення Data Protection: код підтвердження email не підходить для скидання пароля.
public sealed class PasswordResetCodeService
{
    private readonly IDataProtector _protector;
    public PasswordResetCodeService(IDataProtectionProvider provider) =>
        _protector = provider.CreateProtector("ZnaiDe.PasswordReset.v1");

    public string Generate() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    public string Protect(string code) => _protector.Protect(code);
    public bool Matches(string protectedCode, string supplied)
    {
        if (!PasswordResetRules.HasValidCode(supplied)) return false;
        try
        {
            string stored = _protector.Unprotect(protectedCode);
            return CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(stored), Encoding.ASCII.GetBytes(supplied));
        }
        catch (CryptographicException) { return false; }
    }
}
