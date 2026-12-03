using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace ZnaiDe.Web.Pages.Account;

[Authorize]
[EnableRateLimiting("account")]
[RequestSizeLimit(2_000_000)]
public sealed class EditProfileModel : PageModel
{
    private readonly UserRepository _users;
    public EditProfileModel(UserRepository users) => _users = users;

    [BindProperty] public ProfileInput Input { get; set; } = new();
    [BindProperty] public IFormFile? AvatarUpload { get; set; }
    public UserAccount? Profile { get; private set; }

    public sealed class ProfileInput
    {
        [Required(ErrorMessage = "Введіть ім'я")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Ім'я повинно містити 2–100 символів")]
        public string DisplayName { get; set; } = "";

        [StringLength(25)]
        public string? Phone { get; set; }
    }

    private async Task<bool> LoadProfileAsync()
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int id) || id <= 0)
            return false;
        Profile = await _users.GetProfileByIdAsync(id);
        return Profile is { IsBlocked: false, EmailConfirmed: true };
    }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await LoadProfileAsync()) return RedirectToPage("/Account/Login");
        Input.DisplayName = Profile!.DisplayName;
        Input.Phone = Profile.Phone;
        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync()
    {
        if (!await LoadProfileAsync()) return RedirectToPage("/Account/Login");
        if (!ProfileRules.IsValidDisplayName(Input.DisplayName))
            ModelState.AddModelError("Input.DisplayName", "Ім'я повинно містити 2–100 символів.");
        if (!ProfileRules.TryNormalizePhone(Input.Phone, out string? phone))
            ModelState.AddModelError("Input.Phone", "Введіть коректний телефон: 7–15 цифр, можна з +38.");
        if (!ModelState.IsValid) return Page();
        string name = Input.DisplayName.Trim();
        if (!await _users.UpdateProfileAsync(Profile!.UserId, name, phone))
        {
            ModelState.AddModelError(string.Empty, "Не вдалося зберегти профіль.");
            return Page();
        }

        // Оновлюємо ім'я в cookie, щоб інші сторінки не показували старе значення.
        var claims = User.Claims.Where(c => c.Type != ClaimTypes.Name).ToList();
        claims.Add(new Claim(ClaimTypes.Name, name));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
        TempData["ProfileSaved"] = "Дані профілю оновлено.";
        return RedirectToPage(RoleAccess.ProfilePage(Profile!.Role));
    }

    public async Task<IActionResult> OnPostAvatarAsync()
    {
        if (!await LoadProfileAsync()) return RedirectToPage("/Account/Login");
        if (AvatarUpload is null || AvatarUpload.Length == 0 ||
            AvatarUpload.Length > ProfileRules.MaxAvatarBytes)
        {
            ModelState.AddModelError(string.Empty, "Оберіть фото PNG, JPG або WebP до 1,5 МБ.");
            Input.DisplayName = Profile!.DisplayName;
            Input.Phone = Profile.Phone;
            return Page();
        }
        await using var stream = new MemoryStream((int)AvatarUpload.Length);
        await AvatarUpload.CopyToAsync(stream);
        byte[] bytes = stream.ToArray();
        string? mime = ProfileRules.DetectAvatarMime(bytes);
        if (mime is null || !await _users.SaveAvatarAsync(Profile!.UserId, bytes, mime))
        {
            ModelState.AddModelError(string.Empty, "Файл не є підтримуваним зображенням або не збережений.");
            Input.DisplayName = Profile!.DisplayName;
            Input.Phone = Profile.Phone;
            return Page();
        }
        TempData["ProfileSaved"] = "Фото профілю оновлено.";
        return RedirectToPage(RoleAccess.ProfilePage(Profile!.Role));
    }

    public async Task<IActionResult> OnPostRemoveAvatarAsync()
    {
        if (!await LoadProfileAsync()) return RedirectToPage("/Account/Login");
        await _users.RemoveAvatarAsync(Profile!.UserId);
        TempData["ProfileSaved"] = "Фото профілю видалено.";
        return RedirectToPage(RoleAccess.ProfilePage(Profile!.Role));
    }
}
