using LostFound.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ZnaiDe.Web.Pages.Listings;

public class DetailsModel : PageModel
{
    private readonly ListingRepository _repository;
    private readonly IWebHostEnvironment _environment;

    public DetailsModel(ListingRepository repository, IWebHostEnvironment environment)
    {
        _repository = repository;
        _environment = environment;
    }

    public ListingDetails? Listing { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        Listing = await _repository.GetDetailsAsync(id);
        return Listing is null ? NotFound() : Page();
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
