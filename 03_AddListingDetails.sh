#!/usr/bin/env bash
# ЗнайДе — крок 3: детальна сторінка оголошення, фото і карта.
# Запускати в корені Git-репозиторію: bash 03_AddListingDetails.sh
set -euo pipefail

if [[ ! -f "LostFound.Data/ListingRepository.cs" || \
      ! -f "ZnaiDe.Web/Pages/Listings/Index.cshtml" || \
      ! -f "ZnaiDe.Web/Pages/Shared/_Layout.cshtml" ]]; then
  echo 'Помилка: відкрий Git Bash у D:\project\ZnaiDe і запусти скрипт звідти.' >&2
  exit 1
fi

if [[ -f "ZnaiDe.Web/Pages/Listings/Details.cshtml" || \
      -f "LostFound.Data/ListingRepository.Details.cs" ]]; then
  echo 'Зупинка: сторінка деталей уже існує. Щоб не перезаписати код, нічого не змінюємо.' >&2
  exit 1
fi

if ! grep -q 'class ListingRepository' LostFound.Data/ListingRepository.cs || \
   ! grep -q '_connectionString' LostFound.Data/ListingRepository.cs; then
  echo 'Зупинка: ListingRepository відрізняється від очікуваної версії. Покажи мені цей файл.' >&2
  exit 1
fi

if ! grep -q '</article>' ZnaiDe.Web/Pages/Listings/Index.cshtml; then
  echo 'Зупинка: не знайшов картки оголошень у Index.cshtml.' >&2
  exit 1
fi

if ! grep -q '</head>' ZnaiDe.Web/Pages/Shared/_Layout.cshtml; then
  echo 'Зупинка: не знайшов </head> у _Layout.cshtml.' >&2
  exit 1
fi

if ! grep -q 'RenderSectionAsync("Scripts"' ZnaiDe.Web/Pages/Shared/_Layout.cshtml; then
  echo 'Зупинка: у _Layout.cshtml немає секції Scripts для Leaflet.' >&2
  exit 1
fi

BACKUP="../ZnaiDe_backup/listing_details_$(date +%Y%m%d_%H%M%S)"
mkdir -p "$BACKUP"
cp LostFound.Data/ListingRepository.cs "$BACKUP/ListingRepository.cs"
cp ZnaiDe.Web/Pages/Listings/Index.cshtml "$BACKUP/Index.cshtml"
cp ZnaiDe.Web/Pages/Shared/_Layout.cshtml "$BACKUP/_Layout.cshtml"
echo "Резервні копії у: $BACKUP"

# Додаткові методи в окремому файлі — існуючий пошук і фільтри не переписуємо.
if grep -q 'public class ListingRepository' LostFound.Data/ListingRepository.cs; then
  sed -i 's/public class ListingRepository/public partial class ListingRepository/' LostFound.Data/ListingRepository.cs
elif ! grep -q 'public partial class ListingRepository' LostFound.Data/ListingRepository.cs; then
  echo 'Помилка: незрозуміле оголошення ListingRepository.' >&2
  exit 1
fi

cat > LostFound.Data/ListingDetails.cs <<'CSHARP'
namespace LostFound.Data;

public sealed class ListingDetails
{
    public int ListingId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? PlaceDetails { get; set; }
    public DateTime EventDate { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string District { get; set; } = string.Empty;
    public string LocationName { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public List<ListingPhotoInfo> Photos { get; } = new();
}

public sealed class ListingPhotoInfo
{
    public int PhotoId { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
}
CSHARP

cat > LostFound.Data/ListingRepository.Details.cs <<'CSHARP'
using Microsoft.Data.SqlClient;
using System.Data;

namespace LostFound.Data;

public partial class ListingRepository
{
    // Публічні деталі: Hidden/Closed оголошення тут не показуємо.
    public async Task<ListingDetails?> GetDetailsAsync(int listingId)
    {
        if (listingId <= 0) return null;

        const string sql = """
            SELECT l.ListingId, l.Type, l.Title, l.Description,
                   l.PlaceDetails, l.EventDate, l.Latitude, l.Longitude,
                   c.Name AS CategoryName, loc.District,
                   loc.Name AS LocationName, u.DisplayName AS AuthorName
            FROM dbo.Listings AS l
            JOIN dbo.Categories AS c ON c.CategoryId = l.CategoryId
            JOIN dbo.Locations AS loc ON loc.LocationId = l.LocationId
            JOIN dbo.Users AS u ON u.UserId = l.AuthorId
            WHERE l.ListingId = @Id AND l.Status = N'Active';
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        ListingDetails? result;

        await using (var command = new SqlCommand(sql, connection))
        {
            command.Parameters.Add("@Id", SqlDbType.Int).Value = listingId;
            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow);
            if (!await reader.ReadAsync()) return null;

            result = new ListingDetails
            {
                ListingId = reader.GetInt32(0),
                Type = reader.GetString(1),
                Title = reader.GetString(2),
                Description = reader.GetString(3),
                PlaceDetails = reader.IsDBNull(4) ? null : reader.GetString(4),
                EventDate = reader.GetDateTime(5),
                Latitude = reader.IsDBNull(6) ? null : (double)reader.GetDecimal(6),
                Longitude = reader.IsDBNull(7) ? null : (double)reader.GetDecimal(7),
                CategoryName = reader.GetString(8),
                District = reader.GetString(9),
                LocationName = reader.GetString(10),
                AuthorName = reader.GetString(11)
            };
        }

        const string photosSql = """
            SELECT PhotoId, OriginalFileName, StorageKey, ContentType
            FROM dbo.ListingPhotos
            WHERE ListingId = @Id
            ORDER BY IsPrimary DESC, PhotoId;
            """;

        await using (var command = new SqlCommand(photosSql, connection))
        {
            command.Parameters.Add("@Id", SqlDbType.Int).Value = listingId;
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.Photos.Add(new ListingPhotoInfo
                {
                    PhotoId = reader.GetInt32(0),
                    OriginalFileName = reader.GetString(1),
                    StorageKey = reader.GetString(2),
                    ContentType = reader.GetString(3)
                });
            }
        }

        return result;
    }

    // Дозволяємо читати метадані фото лише активного публічного оголошення.
    public async Task<ListingPhotoInfo?> GetPublicPhotoAsync(int listingId, int photoId)
    {
        if (listingId <= 0 || photoId <= 0) return null;

        const string sql = """
            SELECT p.PhotoId, p.OriginalFileName, p.StorageKey, p.ContentType
            FROM dbo.ListingPhotos AS p
            JOIN dbo.Listings AS l ON l.ListingId = p.ListingId
            WHERE p.PhotoId = @PhotoId AND p.ListingId = @ListingId
              AND l.Status = N'Active';
            """;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@ListingId", SqlDbType.Int).Value = listingId;
        command.Parameters.Add("@PhotoId", SqlDbType.Int).Value = photoId;
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow);
        if (!await reader.ReadAsync()) return null;
        return new ListingPhotoInfo
        {
            PhotoId = reader.GetInt32(0),
            OriginalFileName = reader.GetString(1),
            StorageKey = reader.GetString(2),
            ContentType = reader.GetString(3)
        };
    }
}
CSHARP

mkdir -p ZnaiDe.Web/Pages/Listings
cat > ZnaiDe.Web/Pages/Listings/Details.cshtml.cs <<'CSHARP'
using LostFound.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ZnaiDe.Web.Pages.Listings;

public class DetailsModel : PageModel
{
    private readonly ListingRepository _repository;
    private readonly IWebHostEnvironment _environment;

    public DetailsModel(ListingRepository repository, IWebHostEnvironment environment)
    {
        _repository = repository;
        _environment = environment;
    }

    public ListingDetails? Listing { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        Listing = await _repository.GetDetailsAsync(id);
        return Listing is null ? NotFound() : Page();
    }

    // Фото не віддаємо напряму через StorageKey — тільки через перевірений handler.
    // Майбутнє завантаження файлів має зберігати їх у App_Data/uploads/listings
    // з StorageKey у форматі "listings/<випадкова-назва>.jpg".
    public async Task<IActionResult> OnGetPhotoAsync(int id, int photoId)
    {
        var photo = await _repository.GetPublicPhotoAsync(id, photoId);
        if (photo is null) return NotFound();

        var key = photo.StorageKey.Replace('\\', '/');
        const string prefix = "listings/";
        if (!key.StartsWith(prefix, StringComparison.Ordinal)) return NotFound();

        var fileName = key[prefix.Length..];
        if (string.IsNullOrWhiteSpace(fileName) ||
            fileName.Contains('/') ||
            fileName is "." or ".." ||
            Path.GetFileName(fileName) != fileName)
            return NotFound();

        if (photo.ContentType is not ("image/jpeg" or "image/png" or "image/webp"))
            return NotFound();

        var folder = Path.Combine(_environment.ContentRootPath,
            "App_Data", "uploads", "listings");
        var fullPath = Path.Combine(folder, fileName);
        if (!System.IO.File.Exists(fullPath)) return NotFound();

        return PhysicalFile(fullPath, photo.ContentType);
    }
}
CSHARP

cat > ZnaiDe.Web/Pages/Listings/Details.cshtml <<'RAZOR'
@page "{id:int}"
@model ZnaiDe.Web.Pages.Listings.DetailsModel
@using System.Globalization
@{
    ViewData["Title"] = Model.Listing?.Title ?? "Оголошення";
    var item = Model.Listing!;
    var hasMap = item.Latitude.HasValue && item.Longitude.HasValue;
}

@section Styles {
    @if (hasMap)
    {
        <link rel="stylesheet" href="https://unpkg.com/leaflet@1.9.4/dist/leaflet.css" />
    }
    <style>
        #listing-map { height: 330px; width: 100%; border-radius: 14px; }
        .listing-photo { width: 100%; height: 240px; object-fit: cover; border-radius: 12px; }
    </style>
}

<section class="container py-4">
    <a asp-page="/Listings/Index" class="text-decoration-none">← Повернутися до каталогу</a>
    <div class="mt-4 mb-3">
        @if (item.Type == "Found")
        {
            <span class="badge bg-success mb-2">Знайдено</span>
        }
        else
        {
            <span class="badge bg-warning text-dark mb-2">Загублено</span>
        }
        <h1 class="fw-bold">@item.Title</h1>
        <p class="text-muted">@item.CategoryName · @item.District · @item.EventDate.ToString("dd.MM.yyyy")</p>
    </div>

    <div class="row g-4">
        <div class="col-lg-8">
            <div class="card shadow-sm mb-4">
                <div class="card-body">
                    <h2 class="h5">Фотографії</h2>
                    @if (item.Photos.Count == 0)
                    {
                        <p class="text-muted mb-0">Автор поки що не додав фотографій.</p>
                    }
                    else
                    {
                        <div class="row g-3">
                            @foreach (var photo in item.Photos)
                            {
                                <div class="col-sm-6">
                                    <img class="listing-photo"
                                         src="@(Url.Page("/Listings/Details", "Photo", new { id = item.ListingId, photoId = photo.PhotoId }))"
                                         alt="Фото: @photo.OriginalFileName" loading="lazy" />
                                </div>
                            }
                        </div>
                    }
                </div>
            </div>

            <div class="card shadow-sm mb-4">
                <div class="card-body">
                    <h2 class="h5">Опис речі</h2>
                    <p style="white-space: pre-wrap">@item.Description</p>
                    @if (!string.IsNullOrWhiteSpace(item.PlaceDetails))
                    {
                        <h3 class="h6">Уточнення місця</h3>
                        <p class="mb-0">@item.PlaceDetails</p>
                    }
                </div>
            </div>

            <div class="card shadow-sm mb-4">
                <div class="card-body">
                    <h2 class="h5">Місце втрати або знахідки</h2>
                    <p>@item.LocationName, район @item.District</p>
                    @if (hasMap)
                    {
                        <div id="listing-map" role="region" aria-label="Приблизне місце на карті"
                             data-lat="@(item.Latitude.Value.ToString(CultureInfo.InvariantCulture))"
                             data-lon="@(item.Longitude.Value.ToString(CultureInfo.InvariantCulture))"></div>
                        <p class="text-muted small mt-2 mb-0">
                            Позначка приблизна, вказана автором. Це не місце зберігання речі.
                        </p>
                    }
                    else
                    {
                        <p class="text-muted mb-0">Автор ще не додав позначку на карті.</p>
                    }
                </div>
            </div>
        </div>

        <aside class="col-lg-4">
            <div class="card shadow-sm">
                <div class="card-body">
                    <h2 class="h5">Інформація про оголошення</h2>
                    <dl class="row mb-0">
                        <dt class="col-5">Автор</dt><dd class="col-7">@item.AuthorName</dd>
                        <dt class="col-5">Категорія</dt><dd class="col-7">@item.CategoryName</dd>
                        <dt class="col-5">Дата</dt><dd class="col-7">@item.EventDate.ToString("dd.MM.yyyy")</dd>
                    </dl>
                    <div class="alert alert-light border mt-3 mb-0 small">
                        Подати заявку «Це моя річ» / «Я знайшов» можна буде після реалізації входу в систему.
                    </div>
                </div>
            </div>
        </aside>
    </div>
</section>

@section Scripts {
    @if (hasMap)
    {
        <script src="https://unpkg.com/leaflet@1.9.4/dist/leaflet.js"></script>
        <script>
            (() => {
                const element = document.getElementById('listing-map');
                if (!element || typeof L === 'undefined') return;
                const lat = Number(element.dataset.lat);
                const lon = Number(element.dataset.lon);
                if (!Number.isFinite(lat) || !Number.isFinite(lon)) return;
                const map = L.map(element).setView([lat, lon], 15);
                L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
                    maxZoom: 19,
                    attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
                }).addTo(map);
                L.marker([lat, lon]).addTo(map);
            })();
        </script>
    }
}
RAZOR

# У спільний макет додаємо необов'язкову секцію CSS для карти.
if ! grep -q 'RenderSectionAsync("Styles"' ZnaiDe.Web/Pages/Shared/_Layout.cshtml; then
  awk '/<\/head>/{print "    @await RenderSectionAsync(\"Styles\", required: false)"} {print}' \
    ZnaiDe.Web/Pages/Shared/_Layout.cshtml > ZnaiDe.Web/Pages/Shared/_Layout.cshtml.tmp
  mv ZnaiDe.Web/Pages/Shared/_Layout.cshtml.tmp ZnaiDe.Web/Pages/Shared/_Layout.cshtml
fi

# Додаємо кнопку до кожної картки каталогу, не змінюючи логіку фільтрів.
if ! grep -q 'asp-page="/Listings/Details"' ZnaiDe.Web/Pages/Listings/Index.cshtml; then
  awk '/<\/article>/{
    print "                        <div class=\"card-footer bg-white border-0\">"
    print "                            <a asp-page=\"/Listings/Details\" asp-route-id=\"@listing.ListingId\""
    print "                               class=\"btn btn-outline-primary btn-sm\">Детальніше</a>"
    print "                        </div>"
  } {print}' ZnaiDe.Web/Pages/Listings/Index.cshtml > ZnaiDe.Web/Pages/Listings/Index.cshtml.tmp
  mv ZnaiDe.Web/Pages/Listings/Index.cshtml.tmp ZnaiDe.Web/Pages/Listings/Index.cshtml
fi

cat > database/10_DemoMapCoordinates.sql <<'SQL'
-- НЕОБОВ'ЯЗКОВИЙ СКРИПТ. Лише для локального демонстраційного оголошення.
-- Приблизна навчальна позначка в центрі Тернополя, а не реальна знахідка.
USE [ZnaiDeDB];
GO
UPDATE dbo.Listings
SET Latitude = 49.553600,
    Longitude = 25.594800,
    UpdatedAt = SYSUTCDATETIME()
WHERE Title = N'Чорний гаманець (демо)'
  AND Type = N'Found'
  AND Latitude IS NULL AND Longitude IS NULL;
GO
SELECT ListingId, Title, Latitude, Longitude
FROM dbo.Listings
WHERE Title = N'Чорний гаманець (демо)';
GO
SQL

cat > docs/Етап_Деталі_Оголошення.md <<'MD'
# Детальна сторінка оголошення — ЗнайДе

- URL: `/Listings/Details/{id}`; дані — `dbo.Listings` + `dbo.Categories` + `dbo.Locations` + `dbo.Users`.
- Через ADO.NET `ListingRepository.GetDetailsAsync` отримуємо повний опис і список публічних фото.
- Невідомий ID та приховані/закриті записи повертають HTTP 404.
- Фото видаються через handler `?handler=Photo&photoId=...`, із перевіркою ID оголошення і фото. Формат ключа майбутнього завантаження: `listings/<випадкове-ім'я>.jpg` та шлях зберігання `ZnaiDe.Web/App_Data/uploads/listings/`.
- Карта Leaflet вмикається лише за наявності двох координат `Latitude`/`Longitude`; OpenStreetMap attribution видима.
- `database/10_DemoMapCoordinates.sql` — окремий **необов'язковий** SQL-скрипт для локальної демонстрації карти на вигаданому оголошенні. Він не виконується автоматично.
- Майбутні завдання: безпечне завантаження файлів, авторизація, заявка «Це моя річ», вибір точки на карті при створенні оголошення.

Перевірки після запуску: `/Listings`, `/Listings/Details/1`, `/Listings/Details/999999`, фільтри каталогу, `dotnet build`, `dotnet test`.
MD

echo 'ГОТОВО. Створено детальну сторінку, додано посилання з каталогу й необов’язкову SQL-демонстрацію карти.'
echo 'Перевір: dotnet build && dotnet test'
echo 'Після запуску сайту відкрий /Listings та натисни Детальніше.'
echo 'ВАЖЛИВО: Git commit/push робимо лише після перевірки.'
