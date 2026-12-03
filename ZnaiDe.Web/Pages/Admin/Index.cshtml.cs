using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace ZnaiDe.Web.Pages.Admin;

[Authorize(Roles = "Admin")]
public sealed class IndexModel : PageModel
{
    private readonly AdminRepository _admins;
    public IndexModel(AdminRepository admins) => _admins = admins;

    public AdminDashboard Dashboard { get; private set; } = new();

    [BindProperty]
    public string NewCategoryName { get; set; } = "";

    [BindProperty]
    public string NewLocationDistrict { get; set; } = "";

    [BindProperty]
    public string NewLocationName { get; set; } = "";

    public async Task<IActionResult> OnGetAsync()
    {
        if (!TryGetUserId(out int adminId)) return Forbid();
        try
        {
            Dashboard = await _admins.GetDashboardAsync(adminId);
            return Page();
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    public async Task<IActionResult> OnPostBlockAsync(int userId, bool blocked)
    {
        if (!TryGetUserId(out int adminId)) return Forbid();
        return await PerformAsync(() => _admins.SetUserBlockedAsync(adminId, userId, blocked),
            blocked ? "Користувача заблоковано." : "Користувача розблоковано.");
    }

    public async Task<IActionResult> OnPostModerateAsync(int listingId, bool hidden)
    {
        if (!TryGetUserId(out int adminId)) return Forbid();
        return await PerformAsync(() => _admins.SetListingHiddenAsync(adminId, listingId, hidden),
            hidden ? "Оголошення приховано з каталогу." : "Оголошення повернуто до каталогу.");
    }

    public async Task<IActionResult> OnPostCategoryActiveAsync(int categoryId, bool active)
    {
        if (!TryGetUserId(out int adminId)) return Forbid();
        return await PerformAsync(() => _admins.SetCategoryActiveAsync(adminId, categoryId, active),
            active ? "Категорію увімкнено." : "Категорію вимкнено.");
    }

    public async Task<IActionResult> OnPostCreateCategoryAsync()
    {
        if (!TryGetUserId(out int adminId)) return Forbid();
        if (!AdminRules.IsValidCategoryName(NewCategoryName))
        {
            TempData["AdminError"] = "Назва категорії має містити від 1 до 100 символів.";
            return RedirectToPage();
        }
        return await PerformAsync(() => _admins.CreateCategoryAsync(adminId, NewCategoryName),
            "Категорію додано.");
    }

    public async Task<IActionResult> OnPostRenameCategoryAsync(int categoryId, string newName)
    {
        if (!TryGetUserId(out int adminId)) return Forbid();
        if (!AdminCatalogRules.ValidCategoryName(newName))
        {
            TempData["AdminError"] = "Назва категорії має містити від 1 до 100 символів.";
            return RedirectToPage();
        }
        return await PerformAsync(() => _admins.RenameCategoryAsync(adminId, categoryId, newName),
            "Назву категорії оновлено.");
    }

    public async Task<IActionResult> OnPostCreateLocationAsync()
    {
        if (!TryGetUserId(out int adminId)) return Forbid();
        if (!AdminCatalogRules.ValidLocation(NewLocationDistrict, NewLocationName))
        {
            TempData["AdminError"] = "Перевірте район (до 100 символів) і назву місця (до 150).";
            return RedirectToPage();
        }
        return await PerformAsync(() => _admins.CreateLocationAsync(adminId, NewLocationDistrict, NewLocationName),
            "Місце додано.");
    }

    public async Task<IActionResult> OnPostRenameLocationAsync(int locationId, string newDistrict, string newName)
    {
        if (!TryGetUserId(out int adminId)) return Forbid();
        if (!AdminCatalogRules.ValidLocation(newDistrict, newName))
        {
            TempData["AdminError"] = "Перевірте назву та район місця.";
            return RedirectToPage();
        }
        return await PerformAsync(() => _admins.RenameLocationAsync(adminId, locationId, newDistrict, newName),
            "Місце оновлено.");
    }

    public async Task<IActionResult> OnPostLocationActiveAsync(int locationId, bool active)
    {
        if (!TryGetUserId(out int adminId)) return Forbid();
        return await PerformAsync(() => _admins.SetLocationActiveAsync(adminId, locationId, active),
            active ? "Місце увімкнено." : "Місце вимкнено.");
    }

    private async Task<IActionResult> PerformAsync(Func<Task<bool>> change, string success)
    {
        try
        {
            if (await change()) TempData["AdminSuccess"] = success;
            else TempData["AdminError"] = "Дію не виконано. Перевірте поточний стан і права доступу.";
        }
        catch (SqlException)
        {
            TempData["AdminError"] = "SQL Server не зміг виконати зміну. Спробуйте пізніше.";
        }
        return RedirectToPage();
    }

    private bool TryGetUserId(out int userId) =>
        int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out userId) && userId > 0;
}
