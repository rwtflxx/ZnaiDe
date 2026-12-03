using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace ZnaiDe.Web.Pages.Applications;

[Authorize(Roles = RoleAccess.Member)]
public sealed class ChatModel : PageModel
{
    private readonly ChatRepository _chats;
    private readonly ReturnRepository _returns;
    private readonly IWebHostEnvironment _environment;

    public ChatModel(ChatRepository chats, ReturnRepository returns, IWebHostEnvironment environment)
    {
        _chats = chats;
        _returns = returns;
        _environment = environment;
    }

    public ChatConversation? Conversation { get; private set; }
    public ReturnProgress? ReturnState { get; private set; }

    [BindProperty]
    [StringLength(ChatRules.MaxMessageLength, ErrorMessage = "Повідомлення задовге (максимум 2000 символів).")]
    public string? Body { get; set; }

    [BindProperty]
    public IFormFile? Photo { get; set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!TryGetCurrentUserId(out int userId)) return Challenge();
        Conversation = await _chats.GetForUserAsync(id, userId);
        if (Conversation is null) return NotFound();
        ReturnState = await _returns.GetForUserAsync(id, userId);
        return Page();
    }

    public async Task<IActionResult> OnPostSendAsync(int id)
    {
        if (!TryGetCurrentUserId(out int userId)) return Challenge();
        Conversation = await _chats.GetForUserAsync(id, userId);
        if (Conversation is null) return NotFound();
        ReturnState = await _returns.GetForUserAsync(id, userId);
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

    public async Task<IActionResult> OnPostEditMessageAsync(int id, int messageId, string? editedBody)
    {
        if (!TryGetCurrentUserId(out int userId)) return Challenge();
        try
        {
            if (id <= 0 || messageId <= 0)
                TempData["ChatError"] = $"Не передано ідентифікатор чату або повідомлення (чат: {id}, повідомлення: {messageId}).";
            else if (!ChatRules.IsValidMessage(editedBody, false))
                TempData["ChatError"] = "Введіть текст повідомлення до 2000 символів.";
            else if (!await _chats.EditMessageAsync(id, messageId, userId, editedBody))
                TempData["ChatError"] = $"Зміни не збережено: перевірте доступ або стан повідомлення (чат: {id}, повідомлення: {messageId}).";
        }
        catch (SqlException) { TempData["ChatError"] = "Не вдалося зберегти зміни."; }
        return RedirectToPage("/Applications/Chat", new { id });
    }

    public async Task<IActionResult> OnPostDeleteMessageAsync(int id, int messageId)
    {
        if (!TryGetCurrentUserId(out int userId)) return Challenge();
        try
        {
            if (id <= 0 || messageId <= 0)
            {
                TempData["ChatError"] = $"Не передано ідентифікатор чату або повідомлення (чат: {id}, повідомлення: {messageId}).";
                return RedirectToPage("/Applications/Chat", new { id });
            }
            var keys = await _chats.DeleteMessageAsync(id, messageId, userId);
            if (keys is null) TempData["ChatError"] =  $"Видалення недоступне: перевірте доступ або стан повідомлення (чат: {id}, повідомлення: {messageId}).";
            else foreach (string key in keys)
            {
                if (!ChatRules.IsSafeStorageKey(key)) continue;
                // Файли видаляємо лише після підтвердженого COMMIT.
                try { System.IO.File.Delete(Path.Combine(_environment.ContentRootPath, "App_Data", "uploads", "messages", key)); }
                catch (IOException) { /* Вкладення вже недоступне через БД. */ }
                catch (UnauthorizedAccessException) { /* Потрібне ручне очищення сховища. */ }
            }
        }
        catch (SqlException) { TempData["ChatError"] = "Не вдалося видалити повідомлення."; }
        return RedirectToPage("/Applications/Chat", new { id });
    }

    public async Task<IActionResult> OnPostInitiateReturnAsync(int id)
    {
        if (!TryGetCurrentUserId(out int userId)) return Challenge();
        // Повторна перевірка права доступу у Stored Procedure.
        try
        {
            await _returns.InitiateAsync(id, userId);
            TempData["ReturnSuccess"] = "Запит на підтвердження передачі надіслано. Очікуємо відповідь іншої сторони.";
        }
        catch (SqlException ex) when (ex.Number is 51030 or 51031 or 51032 or 51033)
        {
            TempData["ReturnError"] = "Не вдалося розпочати повернення. Перевірте статус заявки або свої права.";
        }
        catch (InvalidOperationException)
        {
            TempData["ReturnError"] = "Ваш обліковий запис недоступний.";
        }
        catch (SqlException)
        {
            TempData["ReturnError"] = "Помилка SQL Server під час створення повернення.";
        }
        return RedirectToPage("/Applications/Chat", new { id });
    }

    public async Task<IActionResult> OnPostConfirmReturnAsync(int id, int returnId)
    {
        if (!TryGetCurrentUserId(out int userId)) return Challenge();
        // Не покладаємося на приховані поля: перевіряємо належність повернення заявці.
        var progress = await _returns.GetForUserAsync(id, userId);
        if (progress is null || progress.ReturnId != returnId) return NotFound();
        try
        {
            await _returns.ConfirmAsync(returnId, userId);
            TempData["ReturnSuccess"] = "Повернення підтверджено. Оголошення закрито автоматично.";
        }
        catch (SqlException ex) when (ex.Number is 51040 or 51041 or 51042)
        {
            TempData["ReturnError"] = "Неможливо підтвердити повернення. Перевірте стан заявки та свої права.";
        }
        catch (SqlException)
        {
            TempData["ReturnError"] = "Помилка SQL Server під час підтвердження повернення.";
        }
        return RedirectToPage("/Applications/Chat", new { id });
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
