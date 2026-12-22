using BrickBreaker.Core.Game;
using BrickBreaker.Core.Models;
using BrickBreaker.Core.Services;
using BrickBreaker.Drawing;
using BrickBreaker.Services;

namespace BrickBreaker.ViewModels;

/// <summary>
/// Two-way bound to the controls on the Settings page. Each property writes
/// straight into GameDataService.Settings and saves the file, so a setting is
/// never "shown but not saved".
/// </summary>
public sealed class SettingsViewModel : BaseViewModel
{
    private readonly GameDataService _data;
    private readonly PaddleImageService _images;
    private string? _statusMessage;
    private bool _isBusy;

    public SettingsViewModel(GameDataService data, PaddleImageService images)
    {
        _data = data;
        _images = images;
    }

    private GameSettings S => _data.Settings;

    // ----- Pickers (index into these lists = enum value) -----

    public string[] DifficultyOptions { get; } =
    {
        "Easy  (5 lives, slower ball, big paddle)",
        "Normal  (3 lives)",
        "Hard  (2 lives, fast ball, small paddle)"
    };

    public string[] ThemeOptions { get; } = { "Follow device", "Light", "Dark" };

    public string[] PaletteOptions { get; } = { "Classic", "Neon", "Pastel" };

    public int DifficultyIndex
    {
        get => (int)S.Difficulty;
        set
        {
            if (value < 0 || value == (int)S.Difficulty) return;
            S.Difficulty = (DifficultyLevel)value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DifficultyNote));
            _ = SaveAsync();
        }
    }

    public string DifficultyNote
    {
        get
        {
            var d = DifficultySettings.For(S.Difficulty);
            string note = $"{d.StartingLives} lives · ball speed ×{d.BallSpeedMultiplier:0.00} · paddle {d.PaddleWidth:0} wide";
            if (_data.Progress.SavedRun is { } run && run.Difficulty != S.Difficulty)
                note += $"\nYour saved game keeps its {run.Difficulty} difficulty.";
            return note;
        }
    }

    public int ThemeIndex
    {
        get => (int)S.Theme;
        set
        {
            if (value < 0 || value == (int)S.Theme) return;
            S.Theme = (ThemeChoice)value;
            OnPropertyChanged();
            _ = SaveAsync(); // App.xaml.cs applies the theme when SettingsChanged fires
        }
    }

    public int PaletteIndex
    {
        get => (int)S.Palette;
        set
        {
            if (value < 0 || value == (int)S.Palette) return;
            S.Palette = (BrickPalette)value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PaletteColors));
            _ = SaveAsync();
        }
    }

    /// <summary>Little coloured swatches under the palette picker.</summary>
    public IReadOnlyList<Color> PaletteColors => BrickPalettes.Rows(S.Palette);

    // ----- Switches -----

    public bool ReducedMotion
    {
        get => S.ReducedMotion;
        set
        {
            if (value == S.ReducedMotion) return;
            S.ReducedMotion = value;
            OnPropertyChanged();
            _ = SaveAsync();
        }
    }

    public bool Haptics
    {
        get => S.Haptics;
        set
        {
            if (value == S.Haptics) return;
            S.Haptics = value;
            OnPropertyChanged();
            _ = SaveAsync();
        }
    }

    public bool ShowBallTrail
    {
        get => S.ShowBallTrail;
        set
        {
            if (value == S.ShowBallTrail) return;
            S.ShowBallTrail = value;
            OnPropertyChanged();
            _ = SaveAsync();
        }
    }

    public bool HapticsSupported => DeviceInfo.Current.Platform == DevicePlatform.Android;
    public bool HapticsUnsupported => !HapticsSupported;

    // ----- Custom paddle image -----

    public ImageSource? PaddleImage => _images.GetImageSource(S.PaddleImageFileName);
    public bool HasPaddleImage => _images.GetFullPath(S.PaddleImageFileName) is not null;

    public string? StatusMessage
    {
        get => _statusMessage;
        set
        {
            if (SetProperty(ref _statusMessage, value)) OnPropertyChanged(nameof(HasStatusMessage));
        }
    }

    public bool HasStatusMessage => !string.IsNullOrEmpty(_statusMessage);

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value)) OnPropertyChanged(nameof(IsNotBusy));
        }
    }

    public bool IsNotBusy => !_isBusy;

    public async Task PickPaddleImageAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusMessage = null;
        try
        {
            var result = await _images.PickAndStoreAsync();
            if (result.Cancelled) return;
            if (!result.Success)
            {
                StatusMessage = result.Error;
                return;
            }

            string? old = S.PaddleImageFileName;
            S.PaddleImageFileName = result.FileName;
            if (await SaveAsync())
            {
                _images.Delete(old); // only delete the old one once the new one is saved
                StatusMessage = "Paddle image updated.";
            }
            OnPropertyChanged(nameof(PaddleImage));
            OnPropertyChanged(nameof(HasPaddleImage));
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RemovePaddleImageAsync()
    {
        string? old = S.PaddleImageFileName;
        if (old is null) return;
        S.PaddleImageFileName = null;
        await SaveAsync();
        _images.Delete(old);
        StatusMessage = "Paddle image removed.";
        OnPropertyChanged(nameof(PaddleImage));
        OnPropertyChanged(nameof(HasPaddleImage));
    }

    public async Task ResetProgressAsync()
    {
        bool ok = await _data.ResetProgressAsync();
        StatusMessage = ok ? "Progress reset. Settings were kept." : "Couldn't reset progress.";
        OnPropertyChanged(nameof(DifficultyNote));
    }

    /// <summary>Re-read everything, e.g. after the data finishes loading.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);

    private async Task<bool> SaveAsync()
    {
        bool ok = await _data.SaveSettingsAsync();
        if (!ok) StatusMessage = "Couldn't save settings - they will reset when the app restarts.";
        return ok;
    }
}
