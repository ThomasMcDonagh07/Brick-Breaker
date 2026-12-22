namespace BrickBreaker.Core.Game;

/// <summary>Numbers that change with the Difficulty setting.</summary>
public sealed record DifficultySettings(
    int StartingLives,
    float BallSpeedMultiplier,
    float PaddleWidth,
    float PowerUpChanceMultiplier)
{
    public static DifficultySettings For(DifficultyLevel level) => level switch
    {
        DifficultyLevel.Easy => new DifficultySettings(5, 0.85f, 110f, 1.4f),
        DifficultyLevel.Hard => new DifficultySettings(2, 1.2f, 72f, 0.7f),
        _ => new DifficultySettings(3, 1.0f, 90f, 1.0f)
    };
}
