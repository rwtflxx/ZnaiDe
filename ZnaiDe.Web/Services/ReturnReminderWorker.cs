using LostFound.Data;

namespace ZnaiDe.Web.Services;

// Виконується, доки запущено застосунок ASP.NET Core.
// Для виробничої інфраструктури потрібен постійно запущений хост або окремий планувальник.
public sealed class ReturnReminderWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly AccountEmailSender _email;
    private readonly IConfiguration _config;
    private readonly ILogger<ReturnReminderWorker> _logger;

    public ReturnReminderWorker(IServiceScopeFactory scopes, AccountEmailSender email,
        IConfiguration config, ILogger<ReturnReminderWorker> logger)
    { _scopes = scopes; _email = email; _config = config; _logger = logger; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Без справжнього SMTP і публічної HTTPS-адреси нічого не відправляємо.
                string? baseUrl = _config["Notifications:PublicBaseUrl"];
                if (_email.IsConfigured && Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) &&
                    uri.Scheme == Uri.UriSchemeHttps)
                {
                    await using var scope = _scopes.CreateAsyncScope();
                    var repo = scope.ServiceProvider.GetRequiredService<ReturnReminderRepository>();
                    foreach (int stage in new[] { 72, 24, 0 })
                    {
                        for (int i = 0; i < 20; i++)
                        {
                            int? id = await repo.ClaimNextAsync(stage, stoppingToken);
                            if (id is null) break;
                            var recipient = await repo.GetRecipientAsync(id.Value, stoppingToken);
                            if (recipient is null) continue;
                            try
                            {
                                string url = $"{uri.ToString().TrimEnd('/')}/Applications/Chat?id={recipient.ApplicationId}";
                                await _email.SendReturnNoticeAsync(recipient.Email, recipient.Title, url, stage);
                                await repo.MarkSentAsync(id.Value, stage, stoppingToken);
                            }
                            catch (Exception ex) when (ex is not OperationCanceledException)
                            {
                                // Claim-lease дозволить повторити спробу не раніше, ніж через 30 хв.
                                _logger.LogWarning(ex, "Не вдалося доставити нагадування для ReturnId {ReturnId}", id);
                            }
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка фонової перевірки повернень");
            }
            try { await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
