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
