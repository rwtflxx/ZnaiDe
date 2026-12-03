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

    public EditModel(ListingManageRepository manage,
        CategoryRepository categories, LocationRepository locations)
    {
        _manage = manage;
        _categories = categories;
        _locations = locations;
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
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        var userId = CurrentUserId();
        if (userId is null) return Challenge();
        if (await _manage.GetForOwnerAsync(id, userId.Value) is null)
            return NotFound();

        await LoadOptionsAsync();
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

        try
        {
            if (await _manage.UpdateAsync(listing, userId.Value))
                return RedirectToPage("/Account/Index");

            ModelState.AddModelError(string.Empty,
                "Не вдалося зберегти. Перевірте категорію, місце та статус оголошення.");
        }
        catch (SqlException)
        {
            ModelState.AddModelError(string.Empty,
                "Помилка бази даних під час редагування оголошення.");
        }

        return Page();
    }
}
