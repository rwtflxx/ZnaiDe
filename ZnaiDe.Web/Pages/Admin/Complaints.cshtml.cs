using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace ZnaiDe.Web.Pages.Admin;

[Authorize(Roles = "Admin")]
public sealed class ComplaintsModel : PageModel
{
    private readonly AdminRepository _admins;
    public ComplaintsModel(AdminRepository admins) => _admins = admins;
    public AdminComplaintOverview Overview { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        if (!TryGetAdminId(out int adminId)) return Forbid();
        try
        {
            Overview = await _admins.GetComplaintsAsync(adminId);
            return Page();
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    public async Task<IActionResult> OnPostReviewAsync(int listingId, string decision)
    {
        if (!TryGetAdminId(out int adminId)) return Forbid();
        if (!ListingComplaintRules.IsValidDecision(decision)) return BadRequest();
        try
        {
            if (await _admins.ResolveComplaintAsync(adminId, listingId, decision))
                TempData["ComplaintSuccess"] = decision == "Hide"
                    ? "Оголошення приховано. Скаргу розглянуто."
                    : "Скаргу відхилено. Оголошення залишилося без змін.";
            else TempData["ComplaintError"] = "Скаргу вже розглянули, оголошення закрите або недостатньо прав.";
        }
        catch (SqlException)
        {
            TempData["ComplaintError"] = "Не вдалося обробити скаргу в SQL Server.";
        }
        return RedirectToPage();
    }

    private bool TryGetAdminId(out int adminId) =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out adminId) && adminId > 0;
}
