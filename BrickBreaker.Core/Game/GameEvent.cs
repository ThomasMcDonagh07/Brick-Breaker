namespace BrickBreaker.Core.Game;

/// <summary>
/// Something that happened during an update. The engine only records events;
/// the page decides what to do with them (vibrate, animate a label, save progress).
/// This keeps the engine free of any UI code.
/// </summary>
public readonly record struct GameEvent(GameEventType Type, float X = 0, float Y = 0, PowerUpType? PowerUp = null);

/// <summary>Summary shown on the "level complete" screen.</summary>
public sealed record LevelResult(
    int LevelNumber,
    int LevelScore,
    int TimeBonus,
    int NoLivesLostBonus,
    float TimeSeconds,
    int Stars,
    bool IsFinalLevel);
