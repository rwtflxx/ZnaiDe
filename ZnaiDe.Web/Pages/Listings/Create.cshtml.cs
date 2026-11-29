
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace ZnaiDe.Web.Pages.Listings;

[Authorize]
public class CreateModel : PageModel
{
    private readonly CategoryRepository _categories;
    private readonly LocationRepository _locations;
    private readonly ListingCreateRepository _listings;

    public CreateModel(
        CategoryRepository categories,
        LocationRepository locations,
        ListingCreateRepository listings)
    {
        _categories = categories;
        _locations = locations;
        _listings = listings;
    }

    public List<Category> Categories { get; private set; } = new();
    public List<LocationOption> Locations { get; private set; } = new();

    [BindProperty]
    public ListingInput Input { get; set; } = new();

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
            PlaceDetails = Input.PlaceDetails?.Trim()
        };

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
}
