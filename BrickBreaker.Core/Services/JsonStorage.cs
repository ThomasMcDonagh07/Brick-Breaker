using System.Text.Json;
using System.Text.Json.Serialization;

namespace BrickBreaker.Core.Services;

/// <summary>
/// Saves and loads objects as JSON files in one folder.
/// In the app the folder is FileSystem.AppDataDirectory; in the tests it is a temp folder.
///
/// Error handling:
///  - File doesn't exist (first run)  -> returns the default value.
///  - File is damaged / not valid JSON -> renames it to *.corrupt so it can be inspected,
///                                        and returns the default value. The app never crashes.
///  - Saving writes to a .tmp file first and then replaces the real file, so if the app
///    is killed half way through a save the old file is still intact.
/// </summary>
public sealed class JsonStorage
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        // Store enums as "Hard" instead of 2 - easier to read and survives reordering the enum.
        Converters = { new JsonStringEnumConverter() },
        PropertyNameCaseInsensitive = true
    };

    private readonly string _folder;
    // Only one save at a time, otherwise two quick saves could write the same .tmp file together.
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public JsonStorage(string folder)
    {
        _folder = folder;
    }

    /// <summary>Set after a load if a damaged file was found, so the UI can tell the user.</summary>
    public string? LastWarning { get; private set; }

    public string GetPath(string fileName) => Path.Combine(_folder, fileName);

    public async Task<T> LoadAsync<T>(string fileName, Func<T> createDefault) where T : class
    {
        LastWarning = null;
        string path = GetPath(fileName);
        if (!File.Exists(path))
        {
            return createDefault(); // first run
        }

        try
        {
            await using var stream = File.OpenRead(path);
            var result = await JsonSerializer.DeserializeAsync<T>(stream, Options);
            return result ?? createDefault(); // file contained "null"
        }
        catch (JsonException)
        {
            BackupDamagedFile(path);
            LastWarning = $"{fileName} was damaged and has been reset.";
            return createDefault();
        }
        catch (NotSupportedException)
        {
            BackupDamagedFile(path);
            LastWarning = $"{fileName} could not be read and has been reset.";
            return createDefault();
        }
        catch (IOException)
        {
            LastWarning = $"{fileName} could not be opened.";
            return createDefault();
        }
        catch (UnauthorizedAccessException)
        {
            LastWarning = $"No permission to read {fileName}.";
            return createDefault();
        }
    }

    /// <summary>Saves the object. Returns false (instead of throwing) if the save failed.</summary>
    public async Task<bool> SaveAsync<T>(string fileName, T data)
    {
        string path = GetPath(fileName);
        string tempPath = path + ".tmp";

        await _writeLock.WaitAsync();
        try
        {
            Directory.CreateDirectory(_folder);
            await using (var stream = File.Create(tempPath))
            {
                await JsonSerializer.SerializeAsync(stream, data, Options);
            }
            File.Move(tempPath, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            LastWarning = $"Could not save {fileName}: {ex.Message}";
            return false;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public void Delete(string fileName)
    {
        try
        {
            string path = GetPath(fileName);
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LastWarning = $"Could not delete {fileName}.";
        }
    }

    private static void BackupDamagedFile(string path)
    {
        try
        {
            File.Move(path, path + ".corrupt", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // If we can't even move it, just leave it - the next save will overwrite it.
        }
    }
}
