using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace ZnaiDe.Web.Pages.Applications;

[Authorize(Roles = RoleAccess.Member)]
public class IndexModel : PageModel
{
    private readonly ApplicationRepository _applications;

    public IndexModel(ApplicationRepository applications)
    {
        _applications = applications;
    }

    public ApplicationInbox Inbox { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int userId))
            return Challenge();

        Inbox = await _applications.GetForUserAsync(userId);
        return Page();
    }

    public async Task<IActionResult> OnPostDecideAsync(int id, string decision)
    {
        if (!ApplicationRules.IsDecision(decision)) return BadRequest();
        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int userId))
            return Challenge();

        try
        {
            await _applications.DecideAsync(id, userId, decision);
            TempData["Success"] = decision == "Accepted"
                ? "Заявку прийнято. Тепер можна відкрити приватний чат."
                : "Заявку відхилено.";
        }
        catch (SqlException ex) when (ex.Number is 51020 or 51021 or 51022)
        {
            TempData["Error"] = "Неможливо змінити цю заявку. Перевірте її статус і права доступу.";
        }
        catch (InvalidOperationException)
        {
            TempData["Error"] = "Ваш обліковий запис недоступний.";
        }
        catch (SqlException)
        {
            TempData["Error"] = "Помилка збереження рішення. Спробуйте пізніше.";
        }

        return RedirectToPage("/Applications/Index");
    }
}
