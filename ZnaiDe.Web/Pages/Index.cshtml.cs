
using LostFound.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ZnaiDe.Web.Pages;

public class IndexModel : PageModel
{
    private readonly CategoryRepository _categoryRepository;

    public List<Category> Categories { get; private set; } = new();

    public IndexModel(CategoryRepository categoryRepository)
    {
        _categoryRepository = categoryRepository;
    }

    public async Task OnGetAsync()
    {
        Categories = await _categoryRepository.GetAllAsync();
    }
}
