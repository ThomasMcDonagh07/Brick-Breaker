using BrickBreaker.Core.Game;

namespace BrickBreaker.ViewModels;

/// <summary>The score / level / lives bar at the top of the game page.</summary>
public sealed class GameHudViewModel : BaseViewModel
{
    private int _score;
    private int _lives;
    private int _level;
    private string _levelName = "";
    private string _powerUpText = "";

    public int Score
    {
        get => _score;
        private set => SetProperty(ref _score, value);
    }

    public int Lives
    {
        get => _lives;
        private set
        {
            if (SetProperty(ref _lives, value)) OnPropertyChanged(nameof(LivesText));
        }
    }

    public string LivesText => _lives switch
    {
        <= 0 => "–",
        <= 5 => new string('♥', _lives),
        _ => $"♥ ×{_lives}"
    };

    public int Level
    {
        get => _level;
        private set
        {
            if (SetProperty(ref _level, value)) OnPropertyChanged(nameof(LevelCaption));
        }
    }

    public string LevelCaption => $"LEVEL {_level}";

    public string LevelName
    {
        get => _levelName;
        private set => SetProperty(ref _levelName, value);
    }

    /// <summary>e.g. "Wide 8s  •  Slow 3s  •  3 balls  •  Combo ×4"</summary>
    public string PowerUpText
    {
        get => _powerUpText;
        private set
        {
            if (SetProperty(ref _powerUpText, value)) OnPropertyChanged(nameof(HasPowerUpText));
        }
    }

    public bool HasPowerUpText => _powerUpText.Length > 0;

    /// <summary>Copies the values from the engine. Called every frame.</summary>
    public void Update(GameEngine engine)
    {
        Score = engine.Score;
        Lives = engine.Lives;
        Level = engine.LevelNumber;
        LevelName = engine.LevelName;

        var parts = new List<string>(4);
        if (engine.Paddle.WideTimeLeft > 0) parts.Add($"Wide {MathF.Ceiling(engine.Paddle.WideTimeLeft)}s");
        if (engine.SlowMotionTimeLeft > 0) parts.Add($"Slow {MathF.Ceiling(engine.SlowMotionTimeLeft)}s");
        if (engine.Balls.Count > 1) parts.Add($"{engine.Balls.Count} balls");
        if (engine.Combo >= 3) parts.Add($"Combo ×{engine.Combo}");
        PowerUpText = string.Join("  •  ", parts);
    }
}
