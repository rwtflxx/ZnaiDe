using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace ZnaiDe.Web.Pages.Account;

[EnableRateLimiting("account")]
public class LoginModel : PageModel
{
    private readonly UserRepository _users;
    private readonly IPasswordHasher<UserAccount> _hasher;

    public LoginModel(
        UserRepository users,
        IPasswordHasher<UserAccount> hasher)
    {
        _users = users;
        _hasher = hasher;
    }

    [BindProperty]
    public LoginInput Input { get; set; } = new();

    public string? VerifiedNotice { get; private set; }

    public void OnGet()
    {
        // TempData is encrypted/signed by ASP.NET Core; no email in URL needed.
        if (TempData["VerifiedEmailForLogin"] is string email)
            Input.Email = email;
        VerifiedNotice = TempData["VerifiedLoginNotice"] as string;
    }

    public class LoginInput
    {
        [Required(ErrorMessage = "Введіть email")]
        [EmailAddress(ErrorMessage = "Некоректний email")]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Введіть пароль")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        string email = Input.Email.Trim().ToLowerInvariant();

        var user = await _users.GetByEmailAsync(email);

        var verification = PasswordVerificationResult.Failed;

        if (user is not null && !user.IsBlocked)
        {
            try
            {
                verification = _hasher.VerifyHashedPassword(
                    user, user.PasswordHash, Input.Password);
            }
            catch (FormatException)
            {
                verification = PasswordVerificationResult.Failed;
            }
        }

        if (user is null || user.IsBlocked ||
            verification == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(
                string.Empty,
                "Неправильна електронна пошта або пароль.");

            return Page();
        }

        if (!user.EmailConfirmed)
        {
            ModelState.AddModelError(string.Empty, "Підтвердьте email шестизначним кодом перед входом.");
            return Page();
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
            new("ZnaiDe.AuthVersion", user.AuthVersion.ToString())
        };

        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme);

        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal);

        return RedirectToPage(RoleAccess.DashboardPage(user.Role));
    }
}