namespace LostFound.Data;

public static class ChatRules
{
    public const int MaxMessageLength = 2000;
    public const long MaxImageBytes = 5L * 1024 * 1024;

    // Завершений чат залишається доступним для читання історії.
    public static bool CanViewInStatus(string? status) => status is "Accepted" or "Completed";

    public static bool CanSendInStatus(string? applicationStatus, string? listingStatus) =>
        applicationStatus == "Accepted" && listingStatus == "Active";

    public static string? NormalizeBody(string? body) =>
        string.IsNullOrWhiteSpace(body) ? null : body.Trim();

    public static bool IsValidMessage(string? body, bool hasImage)
    {
        string? text = NormalizeBody(body);
        return (text is not null || hasImage) &&
               (text is null || text.Length <= MaxMessageLength);
    }

    // Довіряємо лише збігу MIME, розширення та фактичного заголовка файлу.
    public static string? GetImageExtension(string? contentType, string? fileName, ReadOnlySpan<byte> bytes)
    {
        string extension = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        if (contentType == "image/jpeg" && (extension is ".jpg" or ".jpeg") &&
            bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return ".jpg";

        if (contentType == "image/png" && extension == ".png" && bytes.Length >= 8 &&
            bytes[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            return ".png";

        if (contentType == "image/webp" && extension == ".webp" && bytes.Length >= 12 &&
            bytes[..4].SequenceEqual("RIFF"u8) && bytes.Slice(8, 4).SequenceEqual("WEBP"u8))
            return ".webp";

        return null;
    }

    // Ключ створюється сервером і не може містити шляхів до сторонніх файлів.
    public static bool IsSafeStorageKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || Path.GetFileName(key) != key ||
            key.Contains('\\') || key.Contains('/'))
            return false;

        string extension = Path.GetExtension(key);
        if (extension is not (".jpg" or ".png" or ".webp")) return false;
        return Guid.TryParseExact(Path.GetFileNameWithoutExtension(key), "N", out _);
    }
}
