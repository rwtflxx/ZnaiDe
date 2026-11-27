using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ZnaiDe.Web.Pages.Account;

[Authorize]
public class DashboardModel : PageModel
{
    private readonly AccountDashboardRepository _repository;

    public DashboardModel(AccountDashboardRepository repository)
    {
        _repository = repository;
    }

    public AccountDashboard? Dashboard { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        // Не приймаємо UserId з URL: інакше можна було б побачити чужий кабінет.
        string? idText = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(idText, out int userId) || userId <= 0)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToPage("/Account/Login");
        }

        Dashboard = await _repository.GetForUserAsync(userId);
        if (Dashboard is null || Dashboard.User.IsBlocked)
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToPage("/Account/Login");
        }

        return Page();
    }
}
