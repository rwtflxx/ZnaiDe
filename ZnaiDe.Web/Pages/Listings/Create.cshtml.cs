
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using LostFound.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace ZnaiDe.Web.Pages.Listings;

[Authorize(Roles = RoleAccess.Member)]
public class CreateModel : PageModel
{
    private readonly CategoryRepository _categories;
    private readonly LocationRepository _locations;
    private readonly ListingCreateRepository _listings;
    private readonly IWebHostEnvironment _environment;

    public CreateModel(
        CategoryRepository categories,
        LocationRepository locations,
        ListingCreateRepository listings,
        IWebHostEnvironment environment)
    {
        _categories = categories;
        _locations = locations;
        _listings = listings;
        _environment = environment;
    }

    public List<Category> Categories { get; private set; } = new();
    public List<LocationOption> Locations { get; private set; } = new();

    [BindProperty]
    public ListingInput Input { get; set; } = new();

    [BindProperty]
    public IFormFile? Photo { get; set; }

    public class ListingInput
    {
        [Required]
        [RegularExpression("^(Lost|Found)$",
            ErrorMessage = "Оберіть тип оголошення.")]
        public string Type { get; set; } = "Found";

        [Required(ErrorMessage = "Введіть назву речі.")]
        [StringLength(150, MinimumLength = 3,
            ErrorMessage = "Назва має містити від 3 до 150 символів.")]
        public string Title { get; set; } = "";

        [Required(ErrorMessage = "Введіть опис.")]
        [StringLength(2000, MinimumLength = 10,
            ErrorMessage = "Опис має містити від 10 до 2000 символів.")]
        public string Description { get; set; } = "";

        [Range(1, int.MaxValue,
            ErrorMessage = "Оберіть категорію.")]
        public int CategoryId { get; set; }

        [Range(1, int.MaxValue,
            ErrorMessage = "Оберіть місце.")]
        public int LocationId { get; set; }

        [Required(ErrorMessage = "Вкажіть дату.")]
        [DataType(DataType.Date)]
        public DateTime EventDate { get; set; } = DateTime.Today;

        [StringLength(250)]
        public string? PlaceDetails { get; set; }

        // Значення передає Leaflet у форматі з крапкою: 49.553600.
        // Розбираємо вручну з InvariantCulture, незалежно від мови Windows.
        public string? Latitude { get; set; }
        public string? Longitude { get; set; }
    }

    private async Task LoadOptionsAsync()
    {
        Categories = await _categories.GetAllAsync();
        Locations = await _locations.GetAllAsync();
    }

    public async Task OnGetAsync()
    {
        await LoadOptionsAsync();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadOptionsAsync();

        if (!ModelState.IsValid)
            return Page();

        if (Input.EventDate.Date > DateTime.Today)
        {
            ModelState.AddModelError(
                "Input.EventDate",
                "Дата не може бути в майбутньому.");

            return Page();
        }

        decimal? latitude = null;
        decimal? longitude = null;
        if (!string.IsNullOrWhiteSpace(Input.Latitude) ||
            !string.IsNullOrWhiteSpace(Input.Longitude))
        {
            const NumberStyles coordinateStyle =
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

            bool validLatitude = decimal.TryParse(
                Input.Latitude, coordinateStyle, CultureInfo.InvariantCulture,
                out decimal lat);
            bool validLongitude = decimal.TryParse(
                Input.Longitude, coordinateStyle, CultureInfo.InvariantCulture,
                out decimal lon);

            if (!validLatitude || !validLongitude ||
                lat is < -90m or > 90m || lon is < -180m or > 180m)
            {
                ModelState.AddModelError(string.Empty,
                    "Позначка на карті некоректна. Виберіть точку ще раз.");
                return Page();
            }

            latitude = lat;
            longitude = lon;
        }

        if (!int.TryParse(
            User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
            out int authorId))
        {
            return Challenge();
        }

        var newListing = new NewListing
        {
            AuthorId = authorId,
            Type = Input.Type,
            Title = Input.Title.Trim(),
            Description = Input.Description.Trim(),
            CategoryId = Input.CategoryId,
            LocationId = Input.LocationId,
            EventDate = Input.EventDate,
            PlaceDetails = Input.PlaceDetails?.Trim(),
            Latitude = latitude,
            Longitude = longitude
        };

        if (Photo is not null)
            return await CreateWithPhotoAsync(newListing, Photo);

        try
        {
            int listingId = await _listings.CreateAsync(newListing);

            return RedirectToPage(
                "/Listings/Details",
                new { id = listingId });
        }
        catch (InvalidOperationException)
        {
            ModelState.AddModelError(
                string.Empty,
                "Не вдалося створити оголошення. Перевірте вибрану категорію та місце.");
        }
        catch (SqlException)
        {
            ModelState.AddModelError(
                string.Empty,
                "Помилка збереження оголошення. Спробуйте ще раз.");
        }

        return Page();
    }

    // Зберігаємо файл поза wwwroot, щоб його міг віддати тільки перевірений Photo handler.
    private async Task<IActionResult> CreateWithPhotoAsync(NewListing item, IFormFile photo)
    {
        const long maxBytes = 5 * 1024 * 1024;
        if (photo.Length < 1 || photo.Length > maxBytes)
        {
            ModelState.AddModelError(nameof(Photo), "Фото має бути від 1 байта до 5 МБ.");
            return Page();
        }

        string ext = Path.GetExtension(photo.FileName).ToLowerInvariant();
        string? mime = ext switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => null
        };
        if (mime is null)
        {
            ModelState.AddModelError(nameof(Photo), "Дозволені лише JPG, PNG та WEBP.");
            return Page();
        }

        string name = $"{Guid.NewGuid():N}{ext}";
        string folder = Path.Combine(_environment.ContentRootPath,
            "App_Data", "uploads", "listings");
        string path = Path.Combine(folder, name);
        bool completed = false;

        try
        {
            Directory.CreateDirectory(folder);
            await using (var stream = new FileStream(path, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
            {
                await photo.CopyToAsync(stream);
            }

            // Не довіряємо лише розширенню чи ContentType, перевіряємо сигнатуру файлу.
            if (!MatchesImageSignature(path, mime))
            {
                ModelState.AddModelError(nameof(Photo),
                    "Вміст файлу не відповідає формату зображення.");
                return Page();
            }

            string originalName = Path.GetFileName(photo.FileName);
            if (originalName.Length > 255)
                originalName = originalName[..255];

            int id = await _listings.CreateWithPhotoAsync(
                item, $"listings/{name}", originalName, mime, photo.Length);
            completed = true;
            return RedirectToPage("/Listings/Details", new { id });
        }
        catch (SqlException)
        {
            ModelState.AddModelError(string.Empty,
                "Не вдалося зберегти оголошення з фотографією в базі даних.");
            return Page();
        }
        catch (IOException)
        {
            ModelState.AddModelError(nameof(Photo), "Не вдалося зберегти фотографію.");
            return Page();
        }
        catch (UnauthorizedAccessException)
        {
            ModelState.AddModelError(nameof(Photo), "Немає доступу для збереження фото.");
            return Page();
        }
        finally
        {
            // Якщо SQL-транзакція не завершилась, прибираємо з диска файл-сироту.
            if (!completed && System.IO.File.Exists(path))
            {
                try { System.IO.File.Delete(path); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    internal static bool MatchesImageSignature(string path, string mime)
    {
        Span<byte> header = stackalloc byte[12];
        using var file = System.IO.File.OpenRead(path);
        if (file.Read(header) < header.Length) return false;

        return mime switch
        {
            "image/jpeg" => header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            "image/png" => header[..8].SequenceEqual(new byte[]
                { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            "image/webp" => header[..4].SequenceEqual("RIFF"u8) &&
                            header[8..12].SequenceEqual("WEBP"u8),
            _ => false
        };
    }
}
