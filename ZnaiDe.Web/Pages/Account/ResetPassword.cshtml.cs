using System.ComponentModel.DataAnnotations;
using LostFound.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using ZnaiDe.Web.Services;

namespace ZnaiDe.Web.Pages.Account;

[EnableRateLimiting("account")]
public sealed class ResetPasswordModel : PageModel
{
    private readonly UserRepository _users;
    private readonly PasswordResetCodeService _codes;
    private readonly IPasswordHasher<UserAccount> _hasher;
    public ResetPasswordModel(UserRepository users, PasswordResetCodeService codes,
        IPasswordHasher<UserAccount> hasher)
    { _users = users; _codes = codes; _hasher = hasher; }

    [BindProperty] public ResetInput Input { get; set; } = new();
    public void OnGet(string? email) => Input.Email = email ?? "";

    public sealed class ResetInput
    {
        [Required, EmailAddress, StringLength(255)] public string Email { get; set; } = "";
        [Required, RegularExpression("^[0-9]{6}$", ErrorMessage = "Код має містити шість цифр")]
        public string Code { get; set; } = "";
        [Required, StringLength(128, MinimumLength = 8), DataType(DataType.Password)]
        public string NewPassword { get; set; } = "";
        [Required, Compare(nameof(NewPassword)), DataType(DataType.Password)]
        public string ConfirmNewPassword { get; set; } = "";
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        string email = Input.Email.Trim().ToLowerInvariant();
        var pending = await _users.GetPendingPasswordResetAsync(email);
        if (pending is null || pending.ExpiresAtUtc <= DateTime.UtcNow ||
            pending.Attempts >= PasswordResetRules.MaxAttempts)
        {
            ModelState.AddModelError(string.Empty, "Код недійсний або прострочений. Запросіть новий.");
            return Page();
        }
        if (!_codes.Matches(pending.ProtectedCode, Input.Code))
        {
            await _users.RegisterPasswordResetFailureAsync(pending.UserId, pending.ProtectedCode);
            ModelState.AddModelError(string.Empty, "Невірний код. Спробуйте ще раз або запросіть новий.");
            return Page();
        }
        var user = await _users.GetByEmailAsync(email);
        if (user is null || user.UserId != pending.UserId || user.IsBlocked || !user.EmailConfirmed)
        {
            ModelState.AddModelError(string.Empty, "Не вдалося відновити пароль.");
            return Page();
        }
        string hash = _hasher.HashPassword(user, Input.NewPassword);
        if (!await _users.CompletePasswordResetAsync(user.UserId, pending.ProtectedCode, hash))
        {
            ModelState.AddModelError(string.Empty, "Код уже використаний або прострочений.");
            return Page();
        }
        TempData["VerifiedLoginNotice"] = "Пароль змінено. Увійдіть із новим паролем.";
        TempData["VerifiedEmailForLogin"] = email;
        return RedirectToPage("/Account/Login");
    }
}
