#!/usr/bin/env bash
# ЗнайДе — етап 4: особистий кабінет користувача.
# Запуск із папки D:\project\ZnaiDe: bash 04_AddAccountDashboard.sh
# Створює нові файли, обережно доповнює Program.cs і _Layout.cshtml.
# Не підключається до SQL Server, не змінює БД, не робить commit/push.
set -euo pipefail

fail() { printf '\nПОМИЛКА: %s\n' "$1" >&2; exit 1; }

[[ -f 'ZnaiDe.Web/Program.cs' && -f 'ZnaiDe.Web/Pages/Shared/_Layout.cshtml' && -f 'LostFound.Data/UserAccount.cs' && -f 'ZnaiDe.Web/Pages/Account/Login.cshtml.cs' ]] || fail 'Відкрий Git Bash саме у D:\project\ZnaiDe. Перевір, що попередній модуль входу вже створено.'

grep -Fq 'var app = builder.Build();' ZnaiDe.Web/Program.cs || fail 'Не знайдено місце для реєстрації нового репозиторію в Program.cs.'
grep -Fq 'GetConnectionString("ZnaiDeDb")' ZnaiDe.Web/Program.cs || fail 'Не знайдено налаштоване з’єднання ZnaiDeDb.'
grep -Fq '@if (User.Identity?.IsAuthenticated == true)' ZnaiDe.Web/Pages/Shared/_Layout.cshtml || fail 'Не знайдено меню авторизованого користувача в _Layout.cshtml.'
grep -Fq 'UserId' LostFound.Data/UserAccount.cs || fail 'UserAccount.cs відрізняється від очікуваного.'

# Ніколи не перезаписуємо раніше створені файли кабінету.
for file in \
    'LostFound.Data/AccountDashboard.cs' \
    'LostFound.Data/AccountDashboardRepository.cs' \
    'ZnaiDe.Web/Pages/Account/Index.cshtml' \
    'ZnaiDe.Web/Pages/Account/Index.cshtml.cs' \
    'LostFound.Tests/AccountDashboardTests.cs' \
    'docs/Етап_Особистий_кабінет.md'; do
    [[ ! -e "$file" ]] || fail "Файл $file вже існує. Щоб нічого не перезаписати, скрипт зупинено."
done

if grep -Fq 'AccountDashboardRepository' ZnaiDe.Web/Program.cs; then
    fail 'AccountDashboardRepository уже зареєстрований у Program.cs. Скрипт не виконуємо повторно.'
fi
if grep -Fq 'asp-page="/Account/Index"' ZnaiDe.Web/Pages/Shared/_Layout.cshtml; then
    fail 'Посилання на кабінет уже є в _Layout.cshtml. Скрипт не виконуємо повторно.'
fi

BACKUP="../ZnaiDe_backup/account_dashboard_$(date +%Y%m%d_%H%M%S)"
mkdir -p "$BACKUP" 'ZnaiDe.Web/Pages/Account' 'docs'
cp ZnaiDe.Web/Program.cs "$BACKUP/Program.cs"
cp ZnaiDe.Web/Pages/Shared/_Layout.cshtml "$BACKUP/_Layout.cshtml"
printf 'Резервні копії попередніх файлів: %s\n' "$BACKUP"

# 1. Моделі даних особистого кабінету.
cat > LostFound.Data/AccountDashboard.cs <<'CSHARP'
using System.Linq;

namespace LostFound.Data;

public sealed class AccountDashboard
{
    public UserAccount User { get; set; } = new();
    public List<AccountListing> Listings { get; } = new();

    public int ActiveCount => Listings.Count(x => x.Status == "Active");
    public int FoundCount => Listings.Count(x => x.Type == "Found");
    public int LostCount => Listings.Count(x => x.Type == "Lost");
}

public sealed class AccountListing
{
    public int ListingId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string District { get; set; } = string.Empty;
    public string LocationName { get; set; } = string.Empty;
    public DateTime EventDate { get; set; }
}
CSHARP

# 2. ADO.NET. Дані беруться ТІЛЬКИ для ID з перевіреної cookie.
cat > LostFound.Data/AccountDashboardRepository.cs <<'CSHARP'
using Microsoft.Data.SqlClient;
using System.Data;

namespace LostFound.Data;

public sealed class AccountDashboardRepository
{
    private readonly string _connectionString;

    public AccountDashboardRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<AccountDashboard?> GetForUserAsync(int userId)
    {
        if (userId <= 0) return null;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        const string userSql = """
            SELECT UserId, DisplayName, Email, Role, IsBlocked, CreatedAt
            FROM dbo.Users
            WHERE UserId = @UserId;
            """;

        var dashboard = new AccountDashboard();

        await using (var command = new SqlCommand(userSql, connection))
        {
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow);
            if (!await reader.ReadAsync()) return null;

            dashboard.User = new UserAccount
            {
                UserId = reader.GetInt32(0),
                DisplayName = reader.GetString(1),
                Email = reader.GetString(2),
                Role = reader.GetString(3),
                IsBlocked = reader.GetBoolean(4),
                CreatedAt = reader.GetDateTime(5)
            };
        }

        // Не показуємо навіть список оголошень заблокованому користувачу.
        if (dashboard.User.IsBlocked) return dashboard;

        const string listingsSql = """
            SELECT l.ListingId, l.Title, l.Type, l.Status,
                   c.Name, loc.District, loc.Name, l.EventDate
            FROM dbo.Listings AS l
            INNER JOIN dbo.Categories AS c ON c.CategoryId = l.CategoryId
            INNER JOIN dbo.Locations AS loc ON loc.LocationId = l.LocationId
            WHERE l.AuthorId = @UserId
            ORDER BY l.CreatedAt DESC, l.ListingId DESC;
            """;

        await using (var command = new SqlCommand(listingsSql, connection))
        {
            command.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                dashboard.Listings.Add(new AccountListing
                {
                    ListingId = reader.GetInt32(0),
                    Title = reader.GetString(1),
                    Type = reader.GetString(2),
                    Status = reader.GetString(3),
                    CategoryName = reader.GetString(4),
                    District = reader.GetString(5),
                    LocationName = reader.GetString(6),
                    EventDate = reader.GetDateTime(7)
                });
            }
        }

        return dashboard;
    }
}
CSHARP

# 3. PageModel: сторінка захищена [Authorize], ID тільки з cookie.
cat > ZnaiDe.Web/Pages/Account/Index.cshtml.cs <<'CSHARP'
using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ZnaiDe.Web.Pages.Account;

[Authorize]
public class DashboardModel : PageModel
{
    private readonly AccountDashboardRepository _repository;

    public DashboardModel(AccountDashboardRepository repository)
    {
        _repository = repository;
    }

    public AccountDashboard? Dashboard { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        // Не приймаємо UserId з URL: інакше можна було б побачити чужий кабінет.
        string? idText = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(idText, out int userId) || userId <= 0)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToPage("/Account/Login");
        }

        Dashboard = await _repository.GetForUserAsync(userId);
        if (Dashboard is null || Dashboard.User.IsBlocked)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToPage("/Account/Login");
        }

        return Page();
    }
}
CSHARP

# 4. Razor: дані профілю, статистика, свої оголошення.
cat > ZnaiDe.Web/Pages/Account/Index.cshtml <<'RAZOR'
@page
@model ZnaiDe.Web.Pages.Account.DashboardModel
@{
    ViewData["Title"] = "Мій кабінет";
}

@if (Model.Dashboard is { } dashboard)
{
    <section class="py-3">
        <h1 class="h2 fw-bold mb-2">Мій кабінет</h1>
        <p class="text-muted mb-4">Ваш профіль та власні оголошення в «ЗнайДе».</p>

        <div class="row g-4">
            <div class="col-lg-4">
                <div class="card shadow-sm h-100">
                    <div class="card-body">
                        <h2 class="h5 mb-3">👤 Мій профіль</h2>
                        <dl class="mb-0">
                            <dt>Ім'я</dt>
                            <dd>@dashboard.User.DisplayName</dd>
                            <dt>Електронна пошта</dt>
                            <dd class="text-break">@dashboard.User.Email</dd>
                            <dt>Роль</dt>
                            <dd>@(dashboard.User.Role == "Admin" ? "Адміністратор" : "Користувач")</dd>
                            <dt>Дата реєстрації</dt>
                            <dd>@dashboard.User.CreatedAt.ToString("dd.MM.yyyy")</dd>
                        </dl>
                        <p class="small text-muted mb-0">Редагування профілю додамо пізніше.</p>
                    </div>
                </div>
            </div>

            <div class="col-lg-8">
                <div class="row g-3 mb-3">
                    <div class="col-sm-4">
                        <div class="card shadow-sm h-100"><div class="card-body">
                            <div class="text-muted small">Усі мої оголошення</div>
                            <div class="fs-2 fw-bold">@dashboard.Listings.Count</div>
                        </div></div>
                    </div>
                    <div class="col-sm-4">
                        <div class="card shadow-sm h-100"><div class="card-body">
                            <div class="text-muted small">Активні</div>
                            <div class="fs-2 fw-bold">@dashboard.ActiveCount</div>
                        </div></div>
                    </div>
                    <div class="col-sm-4">
                        <div class="card shadow-sm h-100"><div class="card-body">
                            <div class="text-muted small">Загублено / Знайдено</div>
                            <div class="fs-2 fw-bold">@dashboard.LostCount / @dashboard.FoundCount</div>
                        </div></div>
                    </div>
                </div>

                <div class="card shadow-sm">
                    <div class="card-body">
                        <h2 class="h5 mb-3">Мої оголошення</h2>

                        @if (dashboard.Listings.Count == 0)
                        {
                            <div class="alert alert-light border mb-0">
                                Ви ще не створювали оголошень. Створення оголошень додамо наступним етапом.
                            </div>
                        }
                        else
                        {
                            <div class="list-group list-group-flush">
                                @foreach (var item in dashboard.Listings)
                                {
                                    <div class="list-group-item px-0">
                                        <div class="d-flex justify-content-between align-items-start gap-2 flex-wrap">
                                            <div>
                                                <div class="fw-semibold">@item.Title</div>
                                                <div class="text-muted small">
                                                    @(item.Type == "Found" ? "Знайдено" : "Загублено") ·
                                                    @item.CategoryName · @item.District ·
                                                    @item.EventDate.ToString("dd.MM.yyyy")
                                                </div>
                                            </div>
                                            <span class="badge @(item.Status == "Active" ? "bg-success" : "bg-secondary")">
                                                @(item.Status == "Active" ? "Активне" : item.Status == "Closed" ? "Закрите" : "Приховане")
                                            </span>
                                        </div>
                                        @if (item.Status == "Active")
                                        {
                                            <a class="small" asp-page="/Listings/Details" asp-route-id="@item.ListingId">
                                                Переглянути оголошення
                                            </a>
                                        }
                                    </div>
                                }
                            </div>
                        }
                    </div>
                </div>
            </div>
        </div>

        <div class="alert alert-light border mt-4">
            <strong>Наступні можливості:</strong> створення й редагування оголошень,
            мої заявки та приватні повідомлення. Наразі ці дії ще не реалізовано.
        </div>
    </section>
}
RAZOR

# 5. Два прості xUnit-тести для підрахунку статистики кабінету.
cat > LostFound.Tests/AccountDashboardTests.cs <<'CSHARP'
using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public class AccountDashboardTests
{
    [Fact]
    public void EmptyDashboard_HasZeroCounters()
    {
        var dashboard = new AccountDashboard();
        Assert.Equal(0, dashboard.ActiveCount);
        Assert.Equal(0, dashboard.LostCount);
        Assert.Equal(0, dashboard.FoundCount);
    }

    [Fact]
    public void Dashboard_CountsListingsByStatusAndType()
    {
        var dashboard = new AccountDashboard();
        dashboard.Listings.Add(new AccountListing { Type = "Found", Status = "Active" });
        dashboard.Listings.Add(new AccountListing { Type = "Lost", Status = "Closed" });
        dashboard.Listings.Add(new AccountListing { Type = "Found", Status = "Active" });

        Assert.Equal(2, dashboard.ActiveCount);
        Assert.Equal(1, dashboard.LostCount);
        Assert.Equal(2, dashboard.FoundCount);
    }
}
CSHARP

# 6. Реєстрація сервісу ДО builder.Build().
TMP_PROGRAM="$(mktemp)"
if awk '
    index($0, "var app = builder.Build();") {
        print "builder.Services.AddScoped<AccountDashboardRepository>("
        print "    _ => new AccountDashboardRepository(connectionString));"
        print ""
        found=1
    }
    { print }
    END { if (!found) exit 1 }
' ZnaiDe.Web/Program.cs > "$TMP_PROGRAM"; then
    cat "$TMP_PROGRAM" > ZnaiDe.Web/Program.cs
    rm -f "$TMP_PROGRAM"
else
    rm -f "$TMP_PROGRAM"
    fail 'Не вдалося додати сервіс у Program.cs; резервна копія збережена.'
fi

# 7. Додаємо «Мій кабінет» лише для авторизованих користувачів.
TMP_LAYOUT="$(mktemp)"
if awk '
    index($0, "@if (User.Identity?.IsAuthenticated == true)") {
        armed=1
        print
        next
    }
    armed && $0 ~ /^[[:space:]]*\{[[:space:]]*\r?$/ {
        print
        print "                            <li class=\"nav-item\">"
        print "                                <a class=\"nav-link\" asp-page=\"/Account/Index\">Мій кабінет</a>"
        print "                            </li>"
        armed=0
        inserted=1
        next
    }
    { print }
    END { if (!inserted) exit 1 }
' ZnaiDe.Web/Pages/Shared/_Layout.cshtml > "$TMP_LAYOUT"; then
    cat "$TMP_LAYOUT" > ZnaiDe.Web/Pages/Shared/_Layout.cshtml
    rm -f "$TMP_LAYOUT"
else
    rm -f "$TMP_LAYOUT"
    fail 'Не вдалося додати посилання в меню. Резервна копія _Layout.cshtml збережена.'
fi

# 8. Нотатка для пояснювальної записки курсової.
cat > 'docs/Етап_Особистий_кабінет.md' <<'DOC'
# Етап: особистий кабінет користувача «ЗнайДе»

- **ZnaiDe.Web/Pages/Account/Index.cshtml** — сторінка профілю й оголошень.
- **ZnaiDe.Web/Pages/Account/Index.cshtml.cs** — захищений `[Authorize]` обробник. Ідентифікатор власника береться з cookie авторизації, а не з URL.
- **LostFound.Data/AccountDashboardRepository.cs** — параметризовані SQL-запити ADO.NET до `dbo.Users`, `dbo.Listings`, `dbo.Categories`, `dbo.Locations`.
- **LostFound.Data/AccountDashboard.cs** — моделі і статистика.
- **LostFound.Tests/AccountDashboardTests.cs** — два модульні тести лічильників (ще не тести SQL CRUD).

## Захист даних

Сторінка вимагає входу. З БД отримує лише профіль поточного користувача та оголошення з `AuthorId = UserId` з cookie. Хеш пароля не завантажується і не показується. Якщо користувача заблоковано, його сеанс припиняється.

## Обмеження цього етапу

Створення і редагування оголошень, заявки, приватні повідомлення та редагування профілю ще не реалізовані. База даних, її дев'ять таблиць і SQL-скрипти не змінюються.
DOC

printf '\nГОТОВО! Особистий кабінет додано.\n'
printf 'Відкрити після запуску сайту: /Account\n'
printf 'Перевірити: dotnet build && dotnet test\n'
printf 'Після перевірки: git status, git diff, git add, git commit, git push\n'
