using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace ZnaiDe.Web.Pages.Account;

[Authorize]
[EnableRateLimiting("account")]
public sealed class ChangePasswordModel : PageModel
{
    private readonly UserRepository _users;
    private readonly IPasswordHasher<UserAccount> _hasher;
    public ChangePasswordModel(UserRepository users, IPasswordHasher<UserAccount> hasher)
    { _users = users; _hasher = hasher; }

    [BindProperty] public PasswordInput Input { get; set; } = new();

    public sealed class PasswordInput
    {
        [Required(ErrorMessage = "Введіть поточний пароль")]
        [DataType(DataType.Password)]
        public string CurrentPassword { get; set; } = "";

        [Required, StringLength(128, MinimumLength = 8, ErrorMessage = "Новий пароль: від 8 до 128 символів")]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = "";

        [Required, Compare(nameof(NewPassword), ErrorMessage = "Паролі не збігаються")]
        [DataType(DataType.Password)]
        public string ConfirmNewPassword { get; set; } = "";
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int id))
            return RedirectToPage("/Account/Login");
        var account = await _users.GetProfileByIdAsync(id);
        if (account is null || account.IsBlocked || !account.EmailConfirmed)
            return RedirectToPage("/Account/Login");
        PasswordVerificationResult verified;
        try { verified = _hasher.VerifyHashedPassword(account, account.PasswordHash, Input.CurrentPassword); }
        catch (FormatException) { verified = PasswordVerificationResult.Failed; }
        if (verified == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError("Input.CurrentPassword", "Поточний пароль неправильний.");
            return Page();
        }
        if (Input.CurrentPassword == Input.NewPassword)
        {
            ModelState.AddModelError("Input.NewPassword", "Новий пароль має відрізнятися від поточного.");
            return Page();
        }
        string newHash = _hasher.HashPassword(account, Input.NewPassword);
        if (!await _users.ChangePasswordAsync(id, account.PasswordHash, newHash))
        {
            ModelState.AddModelError(string.Empty, "Не вдалося змінити пароль. Спробуйте ще раз.");
            return Page();
        }
        // AuthVersion змінився; усі попередні cookie-сесії автоматично відкликані.
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["VerifiedEmailForLogin"] = account.Email;
        TempData["VerifiedLoginNotice"] = "Пароль успішно змінено. Увійдіть із новим паролем.";
        return RedirectToPage("/Account/Login");
    }
}
