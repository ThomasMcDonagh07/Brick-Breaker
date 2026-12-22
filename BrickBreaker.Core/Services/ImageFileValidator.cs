namespace BrickBreaker.Core.Services;

/// <summary>
/// Checks that a picked file really is an image before we copy it into the app.
/// Looking at the first few bytes ("magic numbers") catches files that have been
/// renamed to .png but are not images, which would otherwise fail to display.
/// </summary>
public static class ImageFileValidator
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    public static readonly string[] AllowedExtensions = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp" };

    public static bool HasAllowedExtension(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return false;
        string ext = Path.GetExtension(fileName).ToLowerInvariant();
        return AllowedExtensions.Contains(ext);
    }

    /// <summary>True if the bytes look like PNG, JPEG, GIF, BMP or WEBP.</summary>
    public static bool LooksLikeImage(ReadOnlySpan<byte> header)
    {
        if (header.Length >= 8 &&
            header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47)
            return true; // PNG

        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            return true; // JPEG

        if (header.Length >= 6 && header[0] == (byte)'G' && header[1] == (byte)'I' && header[2] == (byte)'F')
            return true; // GIF

        if (header.Length >= 2 && header[0] == (byte)'B' && header[1] == (byte)'M')
            return true; // BMP

        if (header.Length >= 12 &&
            header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F' &&
            header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P')
            return true; // WEBP

        return false;
    }
}
