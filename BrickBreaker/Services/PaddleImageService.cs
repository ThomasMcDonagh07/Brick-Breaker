using BrickBreaker.Core.Services;

namespace BrickBreaker.Services;

public sealed record PickImageResult(bool Success, bool Cancelled, string? FileName, string? Error)
{
    public static PickImageResult Ok(string fileName) => new(true, false, fileName, null);
    public static PickImageResult WasCancelled() => new(false, true, null, null);
    public static PickImageResult Failed(string error) => new(false, false, null, error);
}

/// <summary>
/// Lets the user choose a picture for their paddle with the MAUI FilePicker.
///
/// The picked file is COPIED into the app data folder. We can't just remember the
/// original path: on Android the picker often gives a temporary cache copy that is
/// deleted later, so the image would disappear after a restart.
/// </summary>
public sealed class PaddleImageService
{
    private static string Folder => FileSystem.AppDataDirectory;

    /// <summary>Full path of the saved image, or null if it's missing (e.g. deleted).</summary>
    public string? GetFullPath(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return null;
        string path = Path.Combine(Folder, fileName);
        return File.Exists(path) ? path : null;
    }

    public ImageSource? GetImageSource(string? fileName)
    {
        string? path = GetFullPath(fileName);
        return path is null ? null : ImageSource.FromFile(path);
    }

    public async Task<PickImageResult> PickAndStoreAsync()
    {
        string? savedPath = null;
        try
        {
            FileResult? picked = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Choose an image for your paddle",
                FileTypes = FilePickerFileType.Images
            });

            if (picked is null) return PickImageResult.WasCancelled();

            if (!ImageFileValidator.HasAllowedExtension(picked.FileName))
                return PickImageResult.Failed("Please choose a PNG, JPG, GIF, BMP or WEBP image.");

            await using Stream source = await picked.OpenReadAsync();

            // Read the first bytes to check it really is an image.
            // (The stream may not support seeking on Android, so we keep these bytes
            //  and write them to the new file ourselves instead of rewinding.)
            byte[] header = new byte[12];
            int headerLength = await source.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);
            if (!ImageFileValidator.LooksLikeImage(header.AsSpan(0, headerLength)))
                return PickImageResult.Failed("That file doesn't look like a valid image.");

            // A new name each time means the Image control never shows a cached old picture.
            string extension = Path.GetExtension(picked.FileName).ToLowerInvariant();
            string fileName = $"paddle_{DateTime.UtcNow:yyyyMMddHHmmssfff}{extension}";
            savedPath = Path.Combine(Folder, fileName);

            await using (FileStream target = File.Create(savedPath))
            {
                await target.WriteAsync(header.AsMemory(0, headerLength));
                await source.CopyToAsync(target);
            }

            if (new FileInfo(savedPath).Length > ImageFileValidator.MaxFileSizeBytes)
            {
                File.Delete(savedPath);
                return PickImageResult.Failed("That image is too large (10 MB maximum).");
            }

            return PickImageResult.Ok(fileName);
        }
        catch (PermissionException)
        {
            return PickImageResult.Failed("Permission to read files was denied.");
        }
        catch (Exception ex)
        {
            // Clean up a half-written copy
            if (savedPath is not null && File.Exists(savedPath))
            {
                try { File.Delete(savedPath); } catch { /* ignore */ }
            }
            return PickImageResult.Failed($"Couldn't load that image: {ex.Message}");
        }
    }

    public void Delete(string? fileName)
    {
        string? path = GetFullPath(fileName);
        if (path is null) return;
        try
        {
            File.Delete(path);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Could not delete old paddle image: {ex.Message}");
        }
    }
}
