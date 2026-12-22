using BrickBreaker.Core.Game;
using BrickBreaker.Core.Services;
using BrickBreaker.Services;

namespace BrickBreaker.ViewModels;

public sealed class MenuViewModel : BaseViewModel
{
    private readonly GameDataService _data;
    private readonly PaddleImageService _images;

    public MenuViewModel(GameDataService data, PaddleImageService images)
    {
        _data = data;
        _images = images;
    }

    public string HighScoreText => _data.Progress.HighScore.ToString("N0");
    public string StarsText => $"{_data.Progress.TotalStars} / {LevelLibrary.Count * 3}";
    public string LevelsText => $"{_data.Progress.HighestUnlockedLevel} / {LevelLibrary.Count}";

    public bool HasSavedRun => _data.Progress.SavedRun is not null;
    public string ContinueText => _data.Progress.SavedRun is { } run
        ? $"Continue  ·  Level {run.Level}  ·  {run.Score:N0} pts"
        : "Continue";

    public ImageSource? PaddleImage => _images.GetImageSource(_data.Settings.PaddleImageFileName);
    public bool HasPaddleImage => _images.GetFullPath(_data.Settings.PaddleImageFileName) is not null;

    public string? Warning => _data.LoadWarning;
    public bool HasWarning => !string.IsNullOrEmpty(Warning);

    /// <summary>Re-reads everything (called each time the menu appears).</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);
}
