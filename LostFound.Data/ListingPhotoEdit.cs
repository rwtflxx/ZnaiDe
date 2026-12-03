namespace LostFound.Data;

public sealed record ListingPhotoEdit(string StorageKey, string OriginalFileName,
    string ContentType, long FileSizeBytes)
{
    public bool IsValid => FileSizeBytes is > 0 and <= 5242880 &&
        OriginalFileName.Length is > 0 and <= 255 &&
        ContentType is "image/jpeg" or "image/png" or "image/webp" &&
        TryGetFileName(StorageKey) is not null;

    public static string? TryGetFileName(string key)
    {
        const string prefix = "listings/";
        if (!key.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var name = key[prefix.Length..];
        return name.Length is > 0 and <= 255 && name is not ("." or "..") &&
            !name.Contains('/') && !name.Contains('\\') && !name.Contains(':') &&
            Path.GetFileName(name) == name ? name : null;
    }
}

public sealed record ListingEditResult(bool Saved, IReadOnlyList<string> RemovedKeys);
