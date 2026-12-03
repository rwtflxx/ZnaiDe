using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace ZnaiDe.Web.Pages.Applications;

[Authorize(Roles = RoleAccess.Member)]
public class NewModel : PageModel
{
    private readonly ApplicationRepository _applications;

    public NewModel(ApplicationRepository applications)
    {
        _applications = applications;
    }

    public ApplicationListing? Listing { get; private set; }

    [BindProperty]
    [Required(ErrorMessage = "Напишіть повідомлення автору.")]
    [StringLength(1000, MinimumLength = 10,
        ErrorMessage = "Напишіть від 10 до 1000 символів.")]
    public string InitialText { get; set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        return await LoadListingAsync(id);
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        var loadResult = await LoadListingAsync(id);
        if (loadResult is not PageResult) return loadResult;

        if (!ModelState.IsValid) return Page();

        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int userId))
            return Challenge();

        try
        {
            await _applications.SubmitAsync(id, userId, InitialText);
            TempData["Success"] = "Заявку надіслано автору оголошення.";
            return RedirectToPage("/Applications/Index");
        }
        catch (SqlException ex) when (ex.Number is 51010 or 51011 or 51012 or 51013)
        {
            string message = ex.Number switch
            {
                51010 => "Оголошення більше не приймає заявок.",
                51011 => "На власне оголошення не можна подати заявку.",
                51012 => "Ваш обліковий запис недоступний.",
                _ => "Активна заявка на цю річ уже існує."
            };
            ModelState.AddModelError(string.Empty, message);
        }
        catch (SqlException)
        {
            ModelState.AddModelError(string.Empty, "Не вдалося надіслати заявку. Спробуйте пізніше.");
        }

        return Page();
    }

    private async Task<IActionResult> LoadListingAsync(int id)
    {
        Listing = await _applications.GetListingForApplicationAsync(id);
        if (Listing is null) return NotFound();

        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int userId))
            return Challenge();

        if (Listing.AuthorId == userId) return Forbid();
        return Page();
    }
}
