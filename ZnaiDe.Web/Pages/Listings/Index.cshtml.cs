
using LostFound.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ZnaiDe.Web.Pages.Listings;

public class IndexModel : PageModel
{
    private readonly ListingRepository _repository;

    public List<ListingSummary> Listings { get; private set; }
        = new();

    public string? SelectedType { get; private set; }

    public IndexModel(ListingRepository repository)
    {
        _repository = repository;
    }

    public async Task OnGetAsync(string? type)
    {
        SelectedType = type is "Lost" or "Found"
            ? type
            : null;

        Listings = await _repository.GetActiveAsync(SelectedType);
    }
}
