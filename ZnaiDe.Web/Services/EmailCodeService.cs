using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using LostFound.Data;
using Microsoft.AspNetCore.DataProtection;

namespace ZnaiDe.Web.Services;

// Код шифрується й автентифікується Data Protection; відкритий код у SQL не записується.
public sealed class EmailCodeService
{
    private readonly IDataProtector _protector;
    public EmailCodeService(IDataProtectionProvider provider) =>
        _protector = provider.CreateProtector("ZnaiDe.EmailCode.v1");

    public string Generate() => RandomNumberGenerator.GetInt32(0, 1_000_000)
        .ToString("D6", CultureInfo.InvariantCulture);

    public string Protect(string code) =>
        _protector.Protect(code);

    public bool Matches(string protectedCode, string supplied)
    {
        if (!EmailCodeRules.HasValidFormat(supplied)) return false;
        try
        {
            var stored = _protector.Unprotect(protectedCode);
            byte[] left = Encoding.ASCII.GetBytes(stored);
            byte[] right = Encoding.ASCII.GetBytes(supplied);
            return CryptographicOperations.FixedTimeEquals(left, right);
        }
        catch (CryptographicException) { return false; }
    }
}
