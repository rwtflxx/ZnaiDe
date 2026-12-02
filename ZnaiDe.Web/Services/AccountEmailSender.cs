using System.Net;
using System.Net.Mail;

namespace ZnaiDe.Web.Services;

// Пароль SMTP — лише User Secrets / конфігурація середовища, не в репозиторії.
public sealed class AccountEmailSender
{
    private readonly IConfiguration _config;
    public AccountEmailSender(IConfiguration config) => _config = config;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_config["Smtp:Host"]) &&
        !string.IsNullOrWhiteSpace(_config["Smtp:From"]) &&
        !string.IsNullOrWhiteSpace(_config["Smtp:Username"]) &&
        !string.IsNullOrWhiteSpace(_config["Smtp:Password"]);

    public async Task SendCodeAsync(string email, string code)
    {
        if (!IsConfigured) throw new InvalidOperationException("SMTP не налаштовано.");
        int port = _config.GetValue<int?>("Smtp:Port") ?? 587;
        if (port < 1 || port > 65535) throw new InvalidOperationException("Невірний SMTP порт.");
        using var message = new MailMessage
        {
            From = new MailAddress(_config["Smtp:From"]!, "ЗнайДе"),
            Subject = "Код підтвердження пошти — ЗнайДе",
            Body = $"Ваш код підтвердження: {code}\nВін діє 10 хвилин.\nЯкщо ви не реєструвалися, проігноруйте це повідомлення.",
            IsBodyHtml = false
        };
        message.To.Add(new MailAddress(email));
        using var smtp = new SmtpClient(_config["Smtp:Host"], port)
        {
            EnableSsl = true,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(_config["Smtp:Username"], _config["Smtp:Password"]),
            DeliveryMethod = SmtpDeliveryMethod.Network
        };
        await smtp.SendMailAsync(message);
    }
}
