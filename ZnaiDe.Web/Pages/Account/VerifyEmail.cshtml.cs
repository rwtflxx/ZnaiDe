using System.ComponentModel.DataAnnotations;
using LostFound.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using ZnaiDe.Web.Services;

namespace ZnaiDe.Web.Pages.Account;

[EnableRateLimiting("account")]
public class VerifyEmailModel : PageModel
{
    private readonly UserRepository _users;
    private readonly EmailCodeService _codes;
    private readonly AccountEmailSender _sender;
    private readonly IWebHostEnvironment _environment;
    private readonly RegistrationSession _registrationSession;

    public VerifyEmailModel(UserRepository users, EmailCodeService codes,
        AccountEmailSender sender, IWebHostEnvironment environment,
        RegistrationSession registrationSession)
    {
        _users = users; _codes = codes; _sender = sender; _environment = environment;
        _registrationSession = registrationSession;
    }

    [BindProperty, Required, EmailAddress, StringLength(255)]
    public string Email { get; set; } = "";

    [BindProperty, Required(ErrorMessage = "Введіть код")]
    [RegularExpression("^[0-9]{6}$", ErrorMessage = "Код має містити 6 цифр")]
    public string Code { get; set; } = "";

    public bool Confirmed { get; private set; }
    public string? DevelopmentCode { get; private set; }
    public string? Notice { get; private set; }
    public string? SentNotice { get; private set; }

    public void OnGet(string? email)
    {
        Email = email?.Trim().ToLowerInvariant() ?? "";
        if (_environment.IsDevelopment())
            DevelopmentCode = TempData["DevEmailCode"] as string;
        Notice = TempData["CodeDeliveryFailed"] as string;
        SentNotice = TempData["CodeSentNotice"] as string;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        string email = Email.Trim().ToLowerInvariant();
        var pending = await _users.GetPendingEmailCodeAsync(email);
        if (pending is null || pending.Attempts >= EmailCodeRules.MaxAttempts ||
            pending.ExpiresAtUtc <= DateTime.UtcNow)
        {
            ModelState.AddModelError(string.Empty, "Код недійсний або прострочений. Запросіть новий.");
            return Page();
        }

        if (!_codes.Matches(pending.ProtectedCode, Code))
        {
            await _users.RegisterEmailCodeFailureAsync(pending.UserId, pending.ProtectedCode);
            ModelState.AddModelError(string.Empty, "Невірний код. Перевірте пошту або запросіть новий.");
            return Page();
        }
        Confirmed = await _users.ConfirmEmailCodeAsync(pending.UserId, pending.ProtectedCode);
        if (!Confirmed)
        {
            ModelState.AddModelError(string.Empty, "Не вдалося підтвердити email. Спробуйте пізніше.");
            return Page();
        }

        // An email code alone does NOT authorize auto sign-in. We also require
        // a valid protected browser ticket issued during this registration.
        bool startedHere = _registrationSession.Matches(HttpContext, pending.UserId);
        _registrationSession.Clear(HttpContext);
        if (startedHere)
        {
            var user = await _users.GetByEmailAsync(email);
            if (user is not null && user.UserId == pending.UserId &&
                user.EmailConfirmed && !user.IsBlocked)
            {
                await RegistrationSession.SignInAsync(HttpContext, user);
                TempData["EmailVerifiedNotice"] = "Пошту підтверджено. Вітаємо в «ЗнайДе»!";
                return RedirectToPage(RoleAccess.DashboardPage(user.Role));
            }
        }

        // The verification email is not a passwordless sign-in credential.
        // If the original registration browser ticket has expired or is absent,
        // use a normal password login, but do not ask for the email a second time.
        TempData["VerifiedEmailForLogin"] = email;
        TempData["VerifiedLoginNotice"] = "Пошту підтверджено. Введіть пароль, щоб увійти.";
        return RedirectToPage("/Account/Login");
    }

    public async Task<IActionResult> OnPostResendAsync()
    {
        // Обов'язковість поля Code стосується тільки підтвердження, не повторного надсилання.
        ModelState.Remove(nameof(Code));
        if (string.IsNullOrWhiteSpace(Email) || Email.Length > 255 ||
            !new EmailAddressAttribute().IsValid(Email))
        {
            ModelState.AddModelError(nameof(Email), "Введіть правильну електронну пошту.");
            return Page();
        }
        Notice = "Якщо акаунт потребує підтвердження, новий код буде надісланий.";
        if (!_sender.IsConfigured && !_environment.IsDevelopment()) return Page();
        string email = Email.Trim().ToLowerInvariant();
        var user = await _users.GetByEmailAsync(email);
        if (user is null || user.IsBlocked || user.EmailConfirmed) return Page();

        string code = _codes.Generate();
        if (!await _users.IssueEmailCodeAsync(user.UserId, _codes.Protect(code)))
        {
            Notice = "Новий код можна запросити не частіше ніж раз на хвилину.";
            return Page();
        }
        if (_sender.IsConfigured)
        {
            try
            {
                await _sender.SendCodeAsync(user.Email, code);
                SentNotice = "Код надіслано на вказану пошту. Перевірте папки «Вхідні» та «Спам».";
                Notice = null;
            }
            catch (Exception ex) when (ex is System.Net.Mail.SmtpException or InvalidOperationException)
            {
                Notice = "Не вдалося відправити лист. Спробуйте пізніше.";
            }
        }
        else if (_environment.IsDevelopment())
            DevelopmentCode = code;
        return Page();
    }
}
