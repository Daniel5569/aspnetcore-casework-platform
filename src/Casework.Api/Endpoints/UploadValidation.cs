namespace Casework.Api.Endpoints;

/// <summary>
/// Defence-in-depth for uploads: a caller cannot smuggle an executable in by renaming it.
/// The extension must be whitelisted <b>and</b> the file's magic bytes must match the claimed
/// type, and the size is capped.
/// </summary>
public static class UploadValidation
{
    public const long MaxSizeBytes = 10 * 1024 * 1024; // 10 MB

    private static readonly Dictionary<string, byte[][]> Signatures = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = [[0x25, 0x50, 0x44, 0x46]],                       // %PDF
        [".png"] = [[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]],
        [".jpg"] = [[0xFF, 0xD8, 0xFF]],
        [".jpeg"] = [[0xFF, 0xD8, 0xFF]]
    };

    public static bool IsAllowed(string fileName, long size, ReadOnlySpan<byte> header, out string error)
    {
        error = string.Empty;

        if (size <= 0 || size > MaxSizeBytes)
        {
            error = $"File size must be between 1 byte and {MaxSizeBytes / (1024 * 1024)} MB.";
            return false;
        }

        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrEmpty(ext) || !Signatures.TryGetValue(ext, out var candidates))
        {
            error = "Only .pdf, .png and .jpg/.jpeg files are accepted.";
            return false;
        }

        foreach (var signature in candidates)
        {
            if (header.Length >= signature.Length && header[..signature.Length].SequenceEqual(signature))
            {
                return true;
            }
        }

        error = "File content does not match its extension (magic-byte check failed).";
        return false;
    }
}
