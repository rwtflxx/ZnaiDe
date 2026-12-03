using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace ZnaiDe.Web.Pages.Listings;

[Authorize(Roles = RoleAccess.Member)]
public class EditModel : PageModel
{
    private readonly ListingManageRepository _manage;
    private readonly CategoryRepository _categories;
    private readonly LocationRepository _locations;
    private readonly ListingRepository _listings;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<EditModel> _logger;
    public ListingPhotoInfo? CurrentPhoto { get; private set; }
    public int ListingId { get; private set; }
    [BindProperty] public IFormFile? Photo { get; set; }
    [BindProperty] public bool RemovePhoto { get; set; }

    public EditModel(ListingManageRepository manage,
        CategoryRepository categories, LocationRepository locations,
        ListingRepository listings, IWebHostEnvironment environment, ILogger<EditModel> logger)
    {
        _manage = manage;
        _categories = categories;
        _locations = locations;
        _listings = listings;
        _environment = environment;
        _logger = logger;
    }

    public List<Category> Categories { get; private set; } = new();
    public List<LocationOption> Locations { get; private set; } = new();

    [BindProperty]
    public EditInput Input { get; set; } = new();

    public class EditInput
    {
        [Required(ErrorMessage = "Введіть назву речі.")]
        [StringLength(150, MinimumLength = 3)]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Введіть опис.")]
        [StringLength(2000, MinimumLength = 10)]
        public string Description { get; set; } = string.Empty;

        [Range(1, int.MaxValue, ErrorMessage = "Оберіть категорію.")]
        public int CategoryId { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Оберіть місце.")]
        public int LocationId { get; set; }

        [Required(ErrorMessage = "Вкажіть дату.")]
        [DataType(DataType.Date)]
        public DateTime EventDate { get; set; }

        [StringLength(250)]
        public string? PlaceDetails { get; set; }

        public string? Latitude { get; set; }
        public string? Longitude { get; set; }
    }

    private int? CurrentUserId() =>
        int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id)
            ? id : null;

    private async Task LoadOptionsAsync()
    {
        Categories = await _categories.GetAllAsync();
        Locations = await _locations.GetAllAsync();
    }

    private async Task LoadPhotoAsync(int id)
    {
        ListingId = id;
        CurrentPhoto = (await _listings.GetDetailsAsync(id))?.Photos.FirstOrDefault();
    }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var userId = CurrentUserId();
        if (userId is null) return Challenge();
        var item = await _manage.GetForOwnerAsync(id, userId.Value);
        if (item is null) return NotFound();

        Input = new EditInput
        {
            Title = item.Title,
            Description = item.Description,
            CategoryId = item.CategoryId,
            LocationId = item.LocationId,
            EventDate = item.EventDate,
            PlaceDetails = item.PlaceDetails,
            Latitude = item.Latitude?.ToString(CultureInfo.InvariantCulture),
            Longitude = item.Longitude?.ToString(CultureInfo.InvariantCulture)
        };
        await LoadOptionsAsync();
        await LoadPhotoAsync(id);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        var userId = CurrentUserId();
        if (userId is null) return Challenge();
        if (await _manage.GetForOwnerAsync(id, userId.Value) is null)
            return NotFound();

        await LoadOptionsAsync();
        await LoadPhotoAsync(id);
        if (!ModelState.IsValid) return Page();

        if (Input.EventDate.Date > DateTime.Today)
        {
            ModelState.AddModelError("Input.EventDate", "Дата не може бути в майбутньому.");
            return Page();
        }

        if (!ListingCoordinateParser.TryParse(Input.Latitude, Input.Longitude,
            out var latitude, out var longitude))
        {
            ModelState.AddModelError(string.Empty,
                "Некоректна позначка на карті. Виберіть місце ще раз.");
            return Page();
        }

        var listing = new EditableListing
        {
            ListingId = id,
            Title = Input.Title.Trim(),
            Description = Input.Description.Trim(),
            CategoryId = Input.CategoryId,
            LocationId = Input.LocationId,
            EventDate = Input.EventDate,
            PlaceDetails = Input.PlaceDetails,
            Latitude = latitude,
            Longitude = longitude
        };

        if (Photo is not null && RemovePhoto)
        {
            ModelState.AddModelError(nameof(Photo), "Оберіть заміну або видалення фото, не обидві дії.");
            return Page();
        }

        string? newPath = null;
        bool saved = false;
        bool databaseAttempted = false;
        try
        {
            ListingPhotoEdit? change = null;
            if (Photo is not null)
            {
                var ext = Path.GetExtension(Photo.FileName).ToLowerInvariant();
                string? mime = ext switch
                {
                    ".jpg" or ".jpeg" => "image/jpeg",
                    ".png" => "image/png",
                    ".webp" => "image/webp",
                    _ => null
                };
                if (mime is null || Photo.Length is < 1 or > 5242880)
                {
                    ModelState.AddModelError(nameof(Photo), "Дозволені JPG, PNG, WEBP до 5 МБ.");
                    return Page();
                }
                var name = $"{Guid.NewGuid():N}{ext}";
                var folder = Path.Combine(_environment.ContentRootPath, "App_Data", "uploads", "listings");
                Directory.CreateDirectory(folder);
                newPath = Path.Combine(folder, name);
                await using (var stream = new FileStream(newPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    await Photo.CopyToAsync(stream);
                if (!CreateModel.MatchesImageSignature(newPath, mime))
                {
                    ModelState.AddModelError(nameof(Photo), "Вміст файлу не відповідає формату зображення.");
                    return Page();
                }
                var original = Path.GetFileName(Photo.FileName.Replace('\\', '/'));
                change = new($"listings/{name}", original[..Math.Min(255, original.Length)], mime, Photo.Length);
            }
            databaseAttempted = true;
            var result = await _manage.UpdateWithPhotoAsync(listing, userId.Value, change, RemovePhoto);
            saved = result.Saved;
            databaseAttempted = false;
            if (saved)
            {
                foreach (var key in result.RemovedKeys)
                {
                    var name = ListingPhotoEdit.TryGetFileName(key);
                    if (name is not null)
                        TryDelete(Path.Combine(_environment.ContentRootPath, "App_Data", "uploads", "listings", name));
                }
                return RedirectToPage("/Listings/Details", new { id });
            }
            ModelState.AddModelError(string.Empty, "Не вдалося зберегти. Перевірте категорію, місце та статус оголошення.");
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Не вдалося зберегти оголошення {ListingId}", id);
            ModelState.AddModelError(string.Empty, "Помилка бази даних. Перевірте стан оголошення перед повторною спробою.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ModelState.AddModelError(nameof(Photo), "Не вдалося зберегти фотографію.");
        }
        finally
        {
            // При невідомому результаті SQL commit не видаляємо потенційно потрібний файл.
            if (!saved && !databaseAttempted && newPath is not null) TryDelete(newPath);
        }
        return Page();
    }

    private void TryDelete(string path)
    {
        try { System.IO.File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { _logger.LogWarning(ex, "Не вдалося видалити старий файл фото."); }
    }
}
