namespace BrickBreaker.Core.Game;

/// <summary>
/// The player's paddle. X is the CENTRE of the paddle, which makes the
/// "where did the ball hit relative to the centre" calculation simple.
/// </summary>
public sealed class Paddle
{
    /// <summary>How quickly the paddle catches up with the finger/mouse. Higher = snappier.</summary>
    private const float FollowRate = 25f;
    private const float WideMultiplier = 1.5f;

    public Paddle(float x, float y, float baseWidth, float height)
    {
        X = x;
        TargetX = x;
        Y = y;
        BaseWidth = baseWidth;
        Width = baseWidth;
        Height = height;
    }

    public float X { get; set; }
    public float Y { get; }
    public float Width { get; private set; }
    public float Height { get; }
    public float BaseWidth { get; }

    /// <summary>Where the player wants the paddle to be (finger or mouse position).</summary>
    public float TargetX { get; set; }

    /// <summary>Seconds left on the wide-paddle power-up.</summary>
    public float WideTimeLeft { get; private set; }

    public Box Bounds => new(X - Width / 2f, Y, Width, Height);

    public void MakeWide(float seconds)
    {
        WideTimeLeft = seconds;
        Width = BaseWidth * WideMultiplier;
    }

    public void ResetWidth()
    {
        WideTimeLeft = 0;
        Width = BaseWidth;
    }

    public void Update(float dt, float worldWidth)
    {
        // Smoothly move towards the target instead of jumping there.
        // 1 - e^(-rate*dt) gives the same feel at 30fps and 120fps.
        float t = 1f - MathF.Exp(-FollowRate * dt);
        X += (TargetX - X) * t;

        if (WideTimeLeft > 0)
        {
            WideTimeLeft -= dt;
            if (WideTimeLeft <= 0) ResetWidth();
        }

        // Keep the paddle inside the walls.
        float half = Width / 2f;
        X = Math.Clamp(X, half, worldWidth - half);
    }
}
