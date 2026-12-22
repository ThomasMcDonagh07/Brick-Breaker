namespace BrickBreaker.Core.Game;

/// <summary>A small fragment thrown out when a brick breaks. Purely cosmetic.</summary>
public sealed class Particle
{
    public float X { get; set; }
    public float Y { get; set; }
    public float VelocityX { get; set; }
    public float VelocityY { get; set; }
    public float Size { get; set; }
    public float Life { get; set; }
    public float MaxLife { get; set; }

    /// <summary>Row of the brick it came from, so it is drawn the same colour.</summary>
    public int ColorIndex { get; set; }
    public BrickType SourceType { get; set; }

    /// <summary>1 when new, 0 when about to disappear.</summary>
    public float Opacity => MaxLife <= 0 ? 0 : Math.Clamp(Life / MaxLife, 0f, 1f);
}
