using BrickBreaker.Core.Game;
using BrickBreaker.Core.Models;

namespace BrickBreaker.Core.Services;

/// <summary>
/// Holds the settings and progress in memory for the whole app (registered as a
/// singleton), and loads/saves them through JsonStorage.
/// Settings and progress are kept in separate files so that resetting progress
/// does not wipe the user's settings, and vice versa.
/// </summary>
public sealed class GameDataService
{
    public const string SettingsFile = "settings.json";
    public const string ProgressFile = "progress.json";

    private readonly JsonStorage _storage;
    private Task? _loadTask;

    public GameDataService(JsonStorage storage)
    {
        _storage = storage;
    }

    public GameSettings Settings { get; private set; } = new();
    public PlayerProgress Progress { get; private set; } = new();
    public bool IsLoaded { get; private set; }

    /// <summary>Message to show the user if a damaged file had to be reset.</summary>
    public string? LoadWarning { get; private set; }

    /// <summary>Raised after a setting is changed and saved, so open pages can react.</summary>
    public event EventHandler? SettingsChanged;

    /// <summary>
    /// Loads both files once. Every page awaits this before using the data, and
    /// because the Task is stored, calling it again doesn't reload the files.
    /// </summary>
    public Task EnsureLoadedAsync() => _loadTask ??= LoadAsync();

    private async Task LoadAsync()
    {
        Settings = await _storage.LoadAsync(SettingsFile, () => new GameSettings());
        string? settingsWarning = _storage.LastWarning;

        Progress = await _storage.LoadAsync(ProgressFile, () => new PlayerProgress());
        string? progressWarning = _storage.LastWarning;

        Settings.Sanitize();
        Progress.Sanitize(LevelLibrary.Count);

        LoadWarning = settingsWarning ?? progressWarning;
        IsLoaded = true;
    }

    public async Task<bool> SaveSettingsAsync()
    {
        bool ok = await _storage.SaveAsync(SettingsFile, Settings);
        SettingsChanged?.Invoke(this, EventArgs.Empty);
        return ok;
    }

    public Task<bool> SaveProgressAsync() => _storage.SaveAsync(ProgressFile, Progress);

    /// <summary>Wipes scores and unlocked levels but keeps settings.</summary>
    public Task<bool> ResetProgressAsync()
    {
        Progress = new PlayerProgress();
        return SaveProgressAsync();
    }

    public string? LastStorageWarning => _storage.LastWarning;
}
