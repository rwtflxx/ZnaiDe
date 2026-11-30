using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace ZnaiDe.Web.Pages.Applications;

[Authorize]
public sealed class ChatModel : PageModel
{
    private readonly ChatRepository _chats;
    private readonly IWebHostEnvironment _environment;

    public ChatModel(ChatRepository chats, IWebHostEnvironment environment)
    {
        _chats = chats;
        _environment = environment;
    }

    public ChatConversation? Conversation { get; private set; }

    [BindProperty]
    [StringLength(ChatRules.MaxMessageLength, ErrorMessage = "Повідомлення задовге (максимум 2000 символів).")]
    public string? Body { get; set; }

    [BindProperty]
    public IFormFile? Photo { get; set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!TryGetCurrentUserId(out int userId)) return Challenge();
        Conversation = await _chats.GetForUserAsync(id, userId);
        return Conversation is null ? NotFound() : Page();
    }

    public async Task<IActionResult> OnPostSendAsync(int id)
    {
        if (!TryGetCurrentUserId(out int userId)) return Challenge();
        Conversation = await _chats.GetForUserAsync(id, userId);
        if (Conversation is null) return NotFound();
        if (!Conversation.CanSend) return BadRequest("Ця заявка більше не приймає повідомлень.");

        if (!ChatRules.IsValidMessage(Body, Photo is not null))
            ModelState.AddModelError(string.Empty, "Введіть текст до 2000 символів або додайте фотографію.");

        if (Photo is not null && (Photo.Length < 1 || Photo.Length > ChatRules.MaxImageBytes))
            ModelState.AddModelError(nameof(Photo), "Розмір фото має бути від 1 байта до 5 МБ.");

        if (!ModelState.IsValid) return Page();

        string? savedPath = null;
        bool savedInDatabase = false;
        try
        {
            NewChatAttachment? attachment = null;
            if (Photo is not null)
            {
                await using var buffer = new MemoryStream((int)Photo.Length);
                await Photo.CopyToAsync(buffer, HttpContext.RequestAborted);
                byte[] contents = buffer.ToArray();

                // Перевіряємо фактичний вміст, а не лише розширення / ContentType браузера.
                string safeOriginalName = Path.GetFileName(Photo.FileName.Replace('\\', '/'));
                string? extension = contents.LongLength == Photo.Length
                    ? ChatRules.GetImageExtension(Photo.ContentType, safeOriginalName, contents)
                    : null;
                if (extension is null || string.IsNullOrWhiteSpace(safeOriginalName) || safeOriginalName.Length > 255)
                {
                    ModelState.AddModelError(nameof(Photo), "Потрібне справжнє JPG, PNG або WEBP-фото з коректною назвою.");
                    return Page();
                }

                string storageKey = Guid.NewGuid().ToString("N") + extension;
                string folder = Path.Combine(_environment.ContentRootPath, "App_Data", "uploads", "messages");
                Directory.CreateDirectory(folder);
                savedPath = Path.Combine(folder, storageKey);
                await System.IO.File.WriteAllBytesAsync(savedPath, contents, HttpContext.RequestAborted);
                attachment = new NewChatAttachment
                {
                    StorageKey = storageKey,
                    OriginalFileName = safeOriginalName,
                    ContentType = Photo.ContentType,
                    FileSizeBytes = contents.LongLength
                };
            }

            // Один SQL-транзакційний запис створює повідомлення та вкладення.
            await _chats.SendAsync(id, userId, Body, attachment);
            savedInDatabase = true;
            return RedirectToPage("/Applications/Chat", new { id });
        }
        catch (SqlException ex) when (ex.Number == 51060)
        {
            ModelState.AddModelError(string.Empty, "Чат більше недоступний для надсилання. Оновіть сторінку.");
        }
        catch (SqlException)
        {
            ModelState.AddModelError(string.Empty, "Не вдалося зберегти повідомлення. Спробуйте ще раз.");
        }
        catch (IOException)
        {
            ModelState.AddModelError(string.Empty, "Не вдалося зберегти фотографію.");
        }
        catch (UnauthorizedAccessException)
        {
            ModelState.AddModelError(string.Empty, "Немає доступу до сховища фотографій.");
        }
        finally
        {
            // Якщо SQL не прийняв повідомлення, не залишаємо сирітський файл.
            if (!savedInDatabase && savedPath is not null)
            {
                try { System.IO.File.Delete(savedPath); }
                catch (IOException) { /* Прибирання збійного завантаження можна повторити вручну. */ }
                catch (UnauthorizedAccessException) { /* Файл не опубліковано в базі. */ }
            }
        }
        return Page();
    }

    public async Task<IActionResult> OnGetPhotoAsync(int id, int attachmentId)
    {
        if (!TryGetCurrentUserId(out int userId)) return Challenge();
        var attachment = await _chats.GetAttachmentForUserAsync(id, attachmentId, userId);
        if (attachment is null || !ChatRules.IsSafeStorageKey(attachment.StorageKey))
            return NotFound();

        string path = Path.Combine(_environment.ContentRootPath, "App_Data", "uploads", "messages", attachment.StorageKey);
        if (!System.IO.File.Exists(path)) return NotFound();
        Response.Headers["Cache-Control"] = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(path, attachment.ContentType);
    }

    private bool TryGetCurrentUserId(out int userId) =>
        int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out userId) && userId > 0;
}
