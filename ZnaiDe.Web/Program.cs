using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using LostFound.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using System.Threading.RateLimiting;
using ZnaiDe.Web.Services;
var builder = WebApplication.CreateBuilder(args);

// Підключаємо Razor Pages
builder.Services.AddRazorPages();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "ZnaiDe.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        // На кожному запиті перевіряємо блокування, роль і версію сесії.
        options.Events.OnValidatePrincipal = async context =>
        {
            if (!int.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out int id))
            {
                context.RejectPrincipal();
                return;
            }
            var users = context.HttpContext.RequestServices.GetRequiredService<UserRepository>();
            var state = await users.GetAuthStateAsync(id);
            string? versionClaim = context.Principal?.FindFirst("ZnaiDe.AuthVersion")?.Value;
            bool valid = AuthenticationRules.IsCookieValid(state,
                context.Principal?.FindFirstValue(ClaimTypes.Role), versionClaim);
            if (!valid)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("account", context =>
    {
        // Public GET pages do not consume attempts to submit forms.
        // POST requests are limited separately for each route and IP address.
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var key = $"{ip}:{context.Request.Path}";
        return HttpMethods.IsGet(context.Request.Method)
            ? RateLimitPartition.GetNoLimiter(key)
            : RateLimitPartition.GetFixedWindowLimiter(
                key,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 15,
                    Window = TimeSpan.FromMinutes(10),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
    });
});

builder.Services.AddDataProtection().SetApplicationName("ZnaiDe");
builder.Services.AddSingleton<EmailCodeService>();
builder.Services.AddSingleton<PasswordResetCodeService>();
builder.Services.AddSingleton<AccountEmailSender>();
builder.Services.AddSingleton<RegistrationSession>();

builder.Services.AddScoped<
    IPasswordHasher<UserAccount>,
    PasswordHasher<UserAccount>>();

// Отримуємо рядок підключення до SQL Server
var connectionString = builder.Configuration
    .GetConnectionString("ZnaiDeDb")
    ?? throw new InvalidOperationException(
        "Не знайдено підключення ZnaiDeDb.");

// Реєструємо репозиторій категорій
builder.Services.AddScoped<CategoryRepository>(
    _ => new CategoryRepository(connectionString));


builder.Services.AddScoped<ListingRepository>(
    _ => new ListingRepository(connectionString));

builder.Services.AddScoped<ListingComplaintRepository>(
    _ => new ListingComplaintRepository(connectionString));

builder.Services.AddScoped<UserRepository>(
    _ => new UserRepository(connectionString));

builder.Services.AddScoped<LocationRepository>(
    _ => new LocationRepository(connectionString));

builder.Services.AddScoped<ListingCreateRepository>(
    _ => new ListingCreateRepository(connectionString));


builder.Services.AddScoped<AccountDashboardRepository>(
    _ => new AccountDashboardRepository(connectionString));

builder.Services.AddScoped<ListingManageRepository>(
    _ => new ListingManageRepository(connectionString));

builder.Services.AddScoped<ApplicationRepository>(
    _ => new ApplicationRepository(connectionString));

builder.Services.AddScoped<ChatRepository>(
    _ => new ChatRepository(connectionString));

builder.Services.AddScoped<ReturnRepository>(
    _ => new ReturnRepository(connectionString));

builder.Services.AddScoped<ReturnReminderRepository>(
    _ => new ReturnReminderRepository(connectionString));
builder.Services.AddHostedService<ReturnReminderWorker>();

builder.Services.AddScoped<AdminRepository>(
    _ => new AdminRepository(connectionString));

builder.Services.AddScoped<ReportsRepository>(
    _ => new ReportsRepository(connectionString));

var app = builder.Build();

// Налаштування обробки HTTP-запитів
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();

app.UseAuthorization();

app.MapStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();
