using System.ComponentModel.DataAnnotations;
using LostFound.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using ZnaiDe.Web.Services;

namespace ZnaiDe.Web.Pages.Account;

[EnableRateLimiting("account")]
public sealed class ForgotPasswordModel : PageModel
{
    private readonly UserRepository _users;
    private readonly PasswordResetCodeService _codes;
    private readonly AccountEmailSender _mail;
    private readonly ILogger<ForgotPasswordModel> _logger;
    public ForgotPasswordModel(UserRepository users, PasswordResetCodeService codes,
        AccountEmailSender mail, ILogger<ForgotPasswordModel> logger)
    { _users = users; _codes = codes; _mail = mail; _logger = logger; }

    [BindProperty, Required, EmailAddress, StringLength(255)]
    public string Email { get; set; } = "";
    public bool Sent { get; private set; }
    public string? Error { get; private set; }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        if (!_mail.IsConfigured)
        {
            Error = "Надсилання листів тимчасово недоступне.";
            return Page();
        }
        string email = Email.Trim().ToLowerInvariant();
        var code = _codes.Generate();
        if (await _users.IssuePasswordResetAsync(email, _codes.Protect(code)))
        {
            try { await _mail.SendResetCodeAsync(email, code); }
            catch (Exception ex) when (ex is System.Net.Mail.SmtpException or InvalidOperationException)
            {
                _logger.LogWarning("Не вдалося доставити лист відновлення пароля.");
            }
        }
        // Однакова відповідь для існуючих, неіснуючих і заблокованих акаунтів.
        Sent = true;
        return Page();
    }
}
