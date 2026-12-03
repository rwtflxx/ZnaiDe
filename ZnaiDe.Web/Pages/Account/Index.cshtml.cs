using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ZnaiDe.Web.Pages.Account;

[Authorize(Roles = RoleAccess.Member)]
public class DashboardModel : PageModel
{
    private readonly AccountDashboardRepository _repository;
    private readonly UserRepository _users;

    public DashboardModel(AccountDashboardRepository repository, UserRepository users)
    {
        _repository = repository;
        _users = users;
    }

    public AccountDashboard? Dashboard { get; private set; }

    // Приватне фото доступне тільки власнику через його авторизовану сесію.
    public async Task<IActionResult> OnGetAvatarAsync()
    {
        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int id) || id <= 0)
            return Unauthorized();
        var avatar = await _users.GetAvatarAsync(id);
        if (avatar is null) return NotFound();
        Response.Headers["Cache-Control"] = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(avatar.Bytes, avatar.ContentType);
    }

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
