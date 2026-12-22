namespace BrickBreaker.Core.Game;

/// <summary>A capsule that falls from a destroyed brick. Catch it with the paddle.</summary>
public sealed class PowerUp
{
    public const float Size = 26f;
    public const float FallSpeed = 140f;

    public PowerUp(PowerUpType type, float x, float y)
    {
        Type = type;
        X = x;
        Y = y;
    }

    public PowerUpType Type { get; }
    public float X { get; set; }
    public float Y { get; set; }
    public bool IsCollected { get; set; }
    public bool IsMissed { get; set; }

    public Box Bounds => new(X - Size / 2f, Y - Size / 2f, Size, Size);

    /// <summary>The letter drawn on the capsule.</summary>
    public string Label => Type switch
    {
        PowerUpType.WidePaddle => "W",
        PowerUpType.ExtraLife => "+",
        PowerUpType.SlowMotion => "S",
        PowerUpType.MultiBall => "M",
        _ => "?"
    };
}
