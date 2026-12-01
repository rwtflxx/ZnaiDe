using Microsoft.AspNetCore.Identity;
using LostFound.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
var builder = WebApplication.CreateBuilder(args);

// Підключаємо Razor Pages
builder.Services.AddRazorPages();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.Cookie.Name = "ZnaiDe.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    });

builder.Services.AddAuthorization();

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

app.UseAuthentication();

app.UseAuthorization();

app.MapStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();
