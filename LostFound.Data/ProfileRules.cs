using System.Text.RegularExpressions;

namespace LostFound.Data;

/// <summary>Перевірка персональних даних і сигнатур зображень без довіри до Content-Type.</summary>
public static class ProfileRules
{
    public const int MaxAvatarBytes = 1_500_000;

    public static bool IsValidDisplayName(string? name) =>
        name is not null && name.Trim().Length is >= 2 and <= 100;

    public static bool TryNormalizePhone(string? value, out string? normalized)
    {
        normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (normalized is null) return true;
        if (normalized.Length > 25 ||
            !Regex.IsMatch(normalized, @"^\+?[0-9 ()-]+$", RegexOptions.CultureInvariant))
            return false;
        int digits = normalized.Count(char.IsDigit);
        return digits is >= 7 and <= 15;
    }

    public static string? DetectAvatarMime(ReadOnlySpan<byte> data)
    {
        if (data.Length == 0 || data.Length > MaxAvatarBytes) return null;
        if (data.Length >= 8 &&
            data[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            return "image/png";
        if (data.Length >= 5 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF &&
            data[^2] == 0xFF && data[^1] == 0xD9)
            return "image/jpeg";
        if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) &&
            data[8..12].SequenceEqual("WEBP"u8))
            return "image/webp";
        return null;
    }
}
