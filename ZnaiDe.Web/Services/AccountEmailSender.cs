using System.Net;
using System.Net.Mail;

namespace ZnaiDe.Web.Services;

// Усі SMTP-секрети — лише в User Secrets або конфігурації середовища.
public sealed class AccountEmailSender
{
    private readonly IConfiguration _config;
    public AccountEmailSender(IConfiguration config) => _config = config;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_config["Smtp:Host"]) &&
        !string.IsNullOrWhiteSpace(_config["Smtp:From"]) &&
        !string.IsNullOrWhiteSpace(_config["Smtp:Username"]) &&
        !string.IsNullOrWhiteSpace(_config["Smtp:Password"]);

    public Task SendCodeAsync(string email, string code) => SendAsync(email,
        "Код підтвердження пошти — ЗнайДе",
        $"Ваш код підтвердження: {code}\nВін діє 10 хвилин.\nЯкщо ви не реєструвалися, проігноруйте це повідомлення.");

    public Task SendResetCodeAsync(string email, string code) => SendAsync(email,
        "Відновлення пароля — ЗнайДе",
        $"Код для відновлення пароля: {code}\nДіє 10 хвилин.\nЯкщо ви не запитували відновлення, проігноруйте лист.");

    public Task SendReturnNoticeAsync(string email, string listing, string url, int stage) => SendAsync(email,
        stage == 0 ? "Підтвердьте передачу речі — ЗнайДе" : "Нагадування про повернення — ЗнайДе",
        $"Для оголошення «{listing}» очікується ваше підтвердження фактичної передачі речі.\n" +
        (stage == 24 ? "Минуло 24 години.\n" : stage == 72 ? "Минуло 72 години. Це останнє нагадування.\n" : "") +
        $"Перевірте статус у приватному чаті: {url}\n" +
        "Якщо передача не відбулася, не підтверджуйте отримання. Не передавайте нікому паролі чи коди.");

    private async Task SendAsync(string email, string subject, string body)
    {
        if (!IsConfigured) throw new InvalidOperationException("SMTP не налаштовано.");
        int port = _config.GetValue<int?>("Smtp:Port") ?? 587;
        if (port is < 1 or > 65535) throw new InvalidOperationException("Неправильний SMTP-порт.");
        using var message = new MailMessage
        {
            From = new MailAddress(_config["Smtp:From"]!, "ЗнайДе"),
            Subject = subject, Body = body, IsBodyHtml = false
        };
        message.To.Add(new MailAddress(email));
        using var smtp = new SmtpClient(_config["Smtp:Host"], port)
        {
            EnableSsl = true, UseDefaultCredentials = false,
            Credentials = new NetworkCredential(_config["Smtp:Username"], _config["Smtp:Password"]),
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 20000
        };
        await smtp.SendMailAsync(message);
    }
}
