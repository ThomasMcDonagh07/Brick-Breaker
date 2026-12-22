namespace BrickBreaker.Core.Game;

/// <summary>The states the game can be in. The page reacts to changes in this value.</summary>
public enum GameState
{
    /// <summary>Ball is resting on the paddle, waiting for the player to launch it.</summary>
    Ready,
    Playing,
    Paused,
    LevelComplete,
    GameOver,
    /// <summary>The final level has been cleared.</summary>
    Victory
}

public enum BrickType
{
    /// <summary>One hit.</summary>
    Normal,
    /// <summary>Two hits.</summary>
    Strong,
    /// <summary>Three hits.</summary>
    Steel,
    /// <summary>Cannot be destroyed and is not needed to finish the level.</summary>
    Unbreakable,
    /// <summary>One hit, and destroys the bricks around it.</summary>
    Explosive
}

public enum PowerUpType
{
    WidePaddle,
    ExtraLife,
    SlowMotion,
    MultiBall
}

public enum GameEventType
{
    WallBounce,
    PaddleBounce,
    BrickDamaged,
    BrickDestroyed,
    UnbreakableHit,
    Explosion,
    PowerUpCollected,
    LifeLost,
    LevelComplete,
    GameOver,
    Victory
}

public enum DifficultyLevel
{
    Easy,
    Normal,
    Hard
}
