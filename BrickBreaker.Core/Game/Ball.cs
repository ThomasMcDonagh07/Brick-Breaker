namespace BrickBreaker.Core.Game;

/// <summary>
/// The ball. Position is the centre of the ball. VelocityX / VelocityY are in
/// world units per SECOND (not per tick) so the game runs at the same speed
/// whatever the frame rate of the device is.
/// </summary>
public sealed class Ball
{
    public const int TrailLength = 8;

    private readonly Queue<(float X, float Y)> _trail = new();

    public Ball(float x, float y, float radius)
    {
        X = x;
        Y = y;
        Radius = radius;
    }

    public float X { get; set; }
    public float Y { get; set; }
    public float VelocityX { get; set; }
    public float VelocityY { get; set; }
    public float Radius { get; }

    /// <summary>Set when the ball falls past the bottom of the screen.</summary>
    public bool IsLost { get; set; }

    public float Speed => MathF.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);

    /// <summary>Recent positions, oldest first. Used to draw the ball trail.</summary>
    public IEnumerable<(float X, float Y)> Trail => _trail;

    /// <summary>Change the speed but keep the same direction.</summary>
    public void SetSpeed(float newSpeed)
    {
        float current = Speed;
        if (current <= 0.0001f) return;
        float factor = newSpeed / current;
        VelocityX *= factor;
        VelocityY *= factor;
    }

    /// <summary>Set the velocity from an angle (0 = straight up, positive = to the right).</summary>
    public void SetDirection(float angleRadians, float speed)
    {
        VelocityX = speed * MathF.Sin(angleRadians);
        VelocityY = -speed * MathF.Cos(angleRadians);
    }

    public void RecordTrail()
    {
        _trail.Enqueue((X, Y));
        while (_trail.Count > TrailLength) _trail.Dequeue();
    }

    public void ClearTrail() => _trail.Clear();
}
