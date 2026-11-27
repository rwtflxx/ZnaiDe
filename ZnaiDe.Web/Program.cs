
using LostFound.Data;

var builder = WebApplication.CreateBuilder(args);

// Підключаємо Razor Pages
builder.Services.AddRazorPages();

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


var app = builder.Build();

// Налаштування обробки HTTP-запитів
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

app.Run();
