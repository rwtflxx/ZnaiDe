#!/usr/bin/env bash
# ЗнайДе: додавання пошуку і фільтрів каталогу через ADO.NET
set -euo pipefail

ROOT="D:/project/ZnaiDe"
# Git Bash використовує /d/...; перевіряємо поточний репозиторій, не залежимо від диска.
if [[ ! -f "ZnaiDe.Web/Pages/Listings/Index.cshtml" || \
      ! -f "ZnaiDe.Web/Pages/Listings/Index.cshtml.cs" || \
      ! -f "LostFound.Data/ListingRepository.cs" ]]; then
  echo "ПОМИЛКА: відкрий Git Bash у D:\\project\\ZnaiDe і запускай скрипт звідти." >&2
  exit 1
fi

BACKUP="../ZnaiDe_backup/filters_$(date +%Y%m%d_%H%M%S)"
mkdir -p "$BACKUP"
cp "LostFound.Data/ListingRepository.cs" "$BACKUP/ListingRepository.cs"
cp "ZnaiDe.Web/Pages/Listings/Index.cshtml.cs" "$BACKUP/Index.cshtml.cs"
cp "ZnaiDe.Web/Pages/Listings/Index.cshtml" "$BACKUP/Index.cshtml"
echo "Резервні копії створено: $BACKUP"

cat > LostFound.Data/ListingRepository.cs <<'CSHARP'
using Microsoft.Data.SqlClient;
using System.Data;

namespace LostFound.Data;

public class ListingRepository
{
    private readonly string _connectionString;

    public ListingRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<List<ListingSummary>> GetActiveAsync(
        string? type = null,
        string? search = null,
        int? categoryId = null,
        string? district = null)
    {
        var listings = new List<ListingSummary>();

        const string sql = """
            SELECT
                l.ListingId,
                l.Type,
                l.Title,
                l.EventDate,
                c.Name AS CategoryName,
                loc.District,
                loc.Name AS LocationName,
                u.DisplayName AS AuthorName
            FROM dbo.Listings AS l
            INNER JOIN dbo.Categories AS c
                ON l.CategoryId = c.CategoryId
            INNER JOIN dbo.Locations AS loc
                ON l.LocationId = loc.LocationId
            INNER JOIN dbo.Users AS u
                ON l.AuthorId = u.UserId
            WHERE l.Status = N'Active'
              AND (@Type IS NULL OR l.Type = @Type)
              AND (@Search IS NULL OR l.Title LIKE N'%' + @Search + N'%')
              AND (@CategoryId IS NULL OR l.CategoryId = @CategoryId)
              AND (@District IS NULL OR loc.District = @District)
            ORDER BY l.CreatedAt DESC, l.ListingId DESC;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add("@Type", SqlDbType.NVarChar, 10).Value =
            string.IsNullOrWhiteSpace(type) ? DBNull.Value : type;
        command.Parameters.Add("@Search", SqlDbType.NVarChar, 150).Value =
            string.IsNullOrWhiteSpace(search) ? DBNull.Value : search;
        command.Parameters.Add("@CategoryId", SqlDbType.Int).Value =
            categoryId.HasValue ? categoryId.Value : DBNull.Value;
        command.Parameters.Add("@District", SqlDbType.NVarChar, 100).Value =
            string.IsNullOrWhiteSpace(district) ? DBNull.Value : district;

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            listings.Add(new ListingSummary
            {
                ListingId = reader.GetInt32(0),
                Type = reader.GetString(1),
                Title = reader.GetString(2),
                EventDate = reader.GetDateTime(3),
                CategoryName = reader.GetString(4),
                District = reader.GetString(5),
                LocationName = reader.GetString(6),
                AuthorName = reader.GetString(7)
            });
        }

        return listings;
    }

    public async Task<List<string>> GetDistrictsAsync()
    {
        var districts = new List<string>();

        const string sql = """
            SELECT DISTINCT loc.District
            FROM dbo.Locations AS loc
            INNER JOIN dbo.Listings AS l
                ON l.LocationId = loc.LocationId
            WHERE l.Status = N'Active'
              AND loc.District IS NOT NULL
              AND LEN(LTRIM(RTRIM(loc.District))) > 0
            ORDER BY loc.District;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
            districts.Add(reader.GetString(0));

        return districts;
    }
}
CSHARP

cat > ZnaiDe.Web/Pages/Listings/Index.cshtml.cs <<'CSHARP'
using LostFound.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ZnaiDe.Web.Pages.Listings;

public class IndexModel : PageModel
{
    private readonly ListingRepository _listingRepository;
    private readonly CategoryRepository _categoryRepository;

    public IndexModel(
        ListingRepository listingRepository,
        CategoryRepository categoryRepository)
    {
        _listingRepository = listingRepository;
        _categoryRepository = categoryRepository;
    }

    public List<ListingSummary> Listings { get; private set; } = new();
    public List<Category> Categories { get; private set; } = new();
    public List<string> Districts { get; private set; } = new();

    public string? SelectedType { get; private set; }
    public string? Search { get; private set; }
    public int? SelectedCategoryId { get; private set; }
    public string? SelectedDistrict { get; private set; }

    public async Task OnGetAsync(
        string? type,
        string? search,
        int? categoryId,
        string? district)
    {
        SelectedType = type is "Lost" or "Found" ? type : null;
        Search = string.IsNullOrWhiteSpace(search)
            ? null
            : search.Trim()[..Math.Min(search.Trim().Length, 150)];
        SelectedCategoryId = categoryId is > 0 ? categoryId : null;
        SelectedDistrict = string.IsNullOrWhiteSpace(district)
            ? null
            : district.Trim();

        Categories = await _categoryRepository.GetAllAsync();
        Districts = await _listingRepository.GetDistrictsAsync();
        Listings = await _listingRepository.GetActiveAsync(
            SelectedType, Search, SelectedCategoryId, SelectedDistrict);
    }
}
CSHARP

cat > ZnaiDe.Web/Pages/Listings/Index.cshtml <<'RAZOR'
@page
@model ZnaiDe.Web.Pages.Listings.IndexModel
@{
    ViewData["Title"] = "Каталог оголошень";
}

<section class="container py-4">
    <div class="mb-4">
        <h1 class="fw-bold">Оголошення</h1>
        <p class="text-muted">Шукайте загублені та знайдені речі в Тернополі.</p>
    </div>

    <form method="get" asp-page="/Listings/Index" class="row g-3 p-3 border rounded-3 bg-light mb-4">
        <div class="col-12 col-lg-4">
            <label class="form-label" for="search">Назва речі</label>
            <input id="search" name="search" type="search" maxlength="150"
                   value="@Model.Search" class="form-control"
                   placeholder="Наприклад, ключі або гаманець" />
        </div>
        <div class="col-6 col-lg-2">
            <label class="form-label" for="type">Тип</label>
            <select id="type" name="type" class="form-select">
                <option value="">Усі</option>
                <option value="Lost" selected="@(Model.SelectedType == "Lost")">Загублено</option>
                <option value="Found" selected="@(Model.SelectedType == "Found")">Знайдено</option>
            </select>
        </div>
        <div class="col-6 col-lg-3">
            <label class="form-label" for="categoryId">Категорія</label>
            <select id="categoryId" name="categoryId" class="form-select">
                <option value="">Усі категорії</option>
                @foreach (var category in Model.Categories)
                {
                    <option value="@category.CategoryId"
                            selected="@(Model.SelectedCategoryId == category.CategoryId)">
                        @category.Name
                    </option>
                }
            </select>
        </div>
        <div class="col-12 col-lg-3">
            <label class="form-label" for="district">Район</label>
            <select id="district" name="district" class="form-select">
                <option value="">Усі райони</option>
                @foreach (var district in Model.Districts)
                {
                    <option value="@district" selected="@(Model.SelectedDistrict == district)">
                        @district
                    </option>
                }
            </select>
        </div>
        <div class="col-12 d-flex gap-2">
            <button type="submit" class="btn btn-primary">Знайти</button>
            <a asp-page="/Listings/Index" class="btn btn-outline-secondary">Скинути фільтри</a>
        </div>
    </form>

    <p class="text-muted">Знайдено оголошень: <strong>@Model.Listings.Count</strong></p>

    @if (Model.Listings.Count == 0)
    {
        <div class="alert alert-info" role="status">
            За цими умовами оголошень не знайдено. Спробуйте змінити фільтри.
        </div>
    }
    else
    {
        <div class="row g-3">
            @foreach (var listing in Model.Listings)
            {
                <div class="col-md-6 col-lg-4">
                    <article class="card h-100 shadow-sm">
                        <div class="card-body">
                            @if (listing.Type == "Found")
                            {
                                <span class="badge bg-success mb-2">Знайдено</span>
                            }
                            else
                            {
                                <span class="badge bg-warning text-dark mb-2">Загублено</span>
                            }
                            <h2 class="h5 card-title">@listing.Title</h2>
                            <p class="mb-1">Категорія: @listing.CategoryName</p>
                            <p class="mb-1">Район: @listing.District</p>
                            <p class="mb-1">Місце: @listing.LocationName</p>
                            <p class="mb-1">Дата: @listing.EventDate.ToString("dd.MM.yyyy")</p>
                            <p class="text-muted small mt-3 mb-0">Автор: @listing.AuthorName</p>
                        </div>
                    </article>
                </div>
            }
        </div>
    }
</section>
RAZOR

echo "Готово. Файли змінено, база даних не змінювалася."
echo "Перевір: dotnet build && dotnet test"
echo "Потім запусти сайт і перевір фільтри. Коміт робимо тільки після перевірки."
