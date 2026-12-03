using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ZnaiDe.Web.Pages.Admin;

[Authorize(Roles = RoleAccess.Administrator)]
public sealed class ProfileModel : PageModel
{
    private readonly UserRepository _users;
    public ProfileModel(UserRepository users) => _users = users;

    public UserAccount? Profile { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int id) || id <= 0)
            return Forbid();

        Profile = await _users.GetProfileByIdAsync(id);
        if (Profile is not { IsBlocked: false, EmailConfirmed: true, Role: RoleAccess.Administrator })
            return Forbid();
        return Page();
    }

    // Фотографія адміністратора доступна лише в його власній сесії.
    public async Task<IActionResult> OnGetAvatarAsync()
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int id) || id <= 0)
            return Forbid();
        var avatar = await _users.GetAvatarAsync(id);
        if (avatar is null) return NotFound();
        Response.Headers["Cache-Control"] = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(avatar.Bytes, avatar.ContentType);
    }
}
