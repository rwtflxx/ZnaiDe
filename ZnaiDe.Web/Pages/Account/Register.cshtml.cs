using System.ComponentModel.DataAnnotations;
using LostFound.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using ZnaiDe.Web.Services;

namespace ZnaiDe.Web.Pages.Account;

[EnableRateLimiting("account")]
public class RegisterModel : PageModel
{
    private readonly UserRepository _users;
    private readonly IPasswordHasher<UserAccount> _hasher;
    private readonly EmailCodeService _codes;
    private readonly AccountEmailSender _sender;
    private readonly IWebHostEnvironment _environment;
    private readonly RegistrationSession _registrationSession;

    public RegisterModel(UserRepository users, IPasswordHasher<UserAccount> hasher,
        EmailCodeService codes, AccountEmailSender sender, IWebHostEnvironment environment,
        RegistrationSession registrationSession)
    {
        _users = users; _hasher = hasher; _codes = codes; _sender = sender;
        _environment = environment;
        _registrationSession = registrationSession;
    }

    [BindProperty]
    public RegisterInput Input { get; set; } = new();

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToPage(User.IsInRole("Admin") ? "/Admin/Index" : "/Account/Index");
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        // Адміністратора не можна зареєструвати через публічну форму.
        if (User.Identity?.IsAuthenticated == true) return Forbid();
        if (!ModelState.IsValid) return Page();
        if (!_sender.IsConfigured && !_environment.IsDevelopment())
        {
            ModelState.AddModelError(string.Empty, "Надсилання листів тимчасово недоступне.");
            return Page();
        }

        string name = Input.DisplayName.Trim();
        string email = Input.Email.Trim().ToLowerInvariant();
        if (name.Length < 2)
        {
            ModelState.AddModelError("Input.DisplayName", "Ім’я має містити щонайменше 2 символи.");
            return Page();
        }
        if (await _users.GetByEmailAsync(email) is not null)
        {
            ModelState.AddModelError("Input.Email", "Акаунт із таким email уже існує.");
            return Page();
        }
        var user = new UserAccount { DisplayName = name, Email = email };
        string hash = _hasher.HashPassword(user, Input.Password);
        int id;
        try { id = await _users.CreateAsync(name, email, hash); }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            ModelState.AddModelError("Input.Email", "Акаунт із таким email уже існує.");
            return Page();
        }

        string code = _codes.Generate();
        bool issued = await _users.IssueEmailCodeAsync(id, _codes.Protect(code));
        if (!issued) throw new InvalidOperationException("Не вдалося створити код підтвердження.");

        // Auto sign-in is permitted only after verification in this same browser.
        _registrationSession.Start(HttpContext, id);

        if (_sender.IsConfigured)
        {
            try
            {
                await _sender.SendCodeAsync(email, code);
                TempData["CodeSentNotice"] = "Код надіслано на вашу пошту. Перевірте папки «Вхідні» та «Спам».";
            }
            catch (Exception ex) when (ex is System.Net.Mail.SmtpException or InvalidOperationException)
            {
                TempData["CodeDeliveryFailed"] = "Лист не вдалося надіслати. Можна повторити надсилання через хвилину.";
            }
        }
        else if (_environment.IsDevelopment())
        {
            // Тільки локальний Development. Це не перевірка власника пошти!
            TempData["DevEmailCode"] = code;
        }
        return RedirectToPage("/Account/VerifyEmail", new { email });
    }

    public sealed class RegisterInput
    {
        [Required(ErrorMessage = "Введіть ім'я")]
        [StringLength(100, MinimumLength = 2)]
        public string DisplayName { get; set; } = "";

        [Required, EmailAddress, StringLength(255)]
        public string Email { get; set; } = "";

        [Required, StringLength(128, MinimumLength = 8)]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";

        [Required, Compare(nameof(Password), ErrorMessage = "Паролі не збігаються")]
        [DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = "";
    }
}
