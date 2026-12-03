using LostFound.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace ZnaiDe.Web.Pages.Listings;

[EnableRateLimiting("account")]
public class DetailsModel : PageModel
{
    private readonly ListingRepository _repository;
    private readonly IWebHostEnvironment _environment;
    private readonly ListingComplaintRepository _complaints;

    public DetailsModel(ListingRepository repository, IWebHostEnvironment environment,
        ListingComplaintRepository complaints)
    {
        _repository = repository;
        _environment = environment;
        _complaints = complaints;
    }

    public ListingDetails? Listing { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        Listing = await _repository.GetDetailsAsync(id);
        return Listing is null ? NotFound() : Page();
    }

    public bool CanReport => Listing is { ReportStatus: "None" } item &&
        User.Identity?.IsAuthenticated == true && User.IsInRole("User") &&
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int id) &&
        id != item.AuthorId;

    public async Task<IActionResult> OnPostReportAsync(int id, string? reason, string? note)
    {
        if (User.Identity?.IsAuthenticated != true)
            return RedirectToPage("/Account/Login");
        if (!User.IsInRole("User")) return Forbid();

        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int reporterId))
            return Forbid();
        if (!ListingComplaintRules.IsValidReason(reason) ||
            !ListingComplaintRules.IsValidNote(note))
        {
            TempData["ReportError"] = "Оберіть причину та перевірте довжину коментаря (до 500 символів).";
            return RedirectToPage(new { id });
        }

        try
        {
            if (await _complaints.SubmitAsync(id, reporterId, reason!, note))
                TempData["ReportSuccess"] = "Скаргу передано адміністратору для перевірки.";
            else
                TempData["ReportError"] = "Скаргу не прийнято: оголошення недоступне, належить вам або вже має скаргу.";
        }
        catch (SqlException)
        {
            TempData["ReportError"] = "Не вдалося надіслати скаргу. Спробуйте пізніше.";
        }
        return RedirectToPage(new { id });
    }

    // Фото не віддаємо напряму через StorageKey — тільки через перевірений handler.
    // Майбутнє завантаження файлів має зберігати їх у App_Data/uploads/listings
    // з StorageKey у форматі "listings/<випадкова-назва>.jpg".
    public async Task<IActionResult> OnGetPhotoAsync(int id, int photoId)
    {
        var photo = await _repository.GetPublicPhotoAsync(id, photoId);
        if (photo is null) return NotFound();

        var key = photo.StorageKey.Replace('\\', '/');
        const string prefix = "listings/";
        if (!key.StartsWith(prefix, StringComparison.Ordinal)) return NotFound();

        var fileName = key[prefix.Length..];
        if (string.IsNullOrWhiteSpace(fileName) ||
            fileName.Contains('/') ||
            fileName is "." or ".." ||
            Path.GetFileName(fileName) != fileName)
            return NotFound();

        if (photo.ContentType is not ("image/jpeg" or "image/png" or "image/webp"))
            return NotFound();

        var folder = Path.Combine(_environment.ContentRootPath,
            "App_Data", "uploads", "listings");
        var fullPath = Path.Combine(folder, fileName);
        if (!System.IO.File.Exists(fullPath)) return NotFound();

        return PhysicalFile(fullPath, photo.ContentType);
    }
}
