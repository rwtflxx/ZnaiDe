using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace ZnaiDe.Web.Pages.Listings;

[Authorize(Roles = RoleAccess.Member)]
public class CloseModel : PageModel
{
    private readonly ListingManageRepository _manage;

    public CloseModel(ListingManageRepository manage)
    {
        _manage = manage;
    }

    public EditableListing? Listing { get; private set; }
    public string? ErrorMessage { get; private set; }

    private int? CurrentUserId() =>
        int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id)
            ? id : null;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var userId = CurrentUserId();
        if (userId is null) return Challenge();
        Listing = await _manage.GetForOwnerAsync(id, userId.Value);
        return Listing is null ? NotFound() : Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        var userId = CurrentUserId();
        if (userId is null) return Challenge();

        Listing = await _manage.GetForOwnerAsync(id, userId.Value);
        if (Listing is null) return NotFound();

        try
        {
            if (await _manage.CloseAsync(id, userId.Value))
                return RedirectToPage("/Account/Index");
            ErrorMessage = "Оголошення вже закрито або немає дозволу на зміну.";
        }
        catch (SqlException)
        {
            ErrorMessage = "Помилка бази даних. Спробуйте пізніше.";
        }

        return Page();
    }
}
