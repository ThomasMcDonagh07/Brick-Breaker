namespace BrickBreaker.Core.Game;

/// <summary>
/// A simple axis-aligned rectangle in game-world units.
/// I use my own type instead of Microsoft.Maui.Graphics.RectF so the game engine
/// has no dependency on MAUI and can be unit-tested in a plain console app.
/// </summary>
public readonly record struct Box(float X, float Y, float Width, float Height)
{
    public float Left => X;
    public float Right => X + Width;
    public float Top => Y;
    public float Bottom => Y + Height;
    public float CenterX => X + Width / 2f;
    public float CenterY => Y + Height / 2f;

    /// <summary>True if the two rectangles overlap (touching edges do not count).</summary>
    public bool Intersects(Box other) =>
        Left < other.Right && Right > other.Left &&
        Top < other.Bottom && Bottom > other.Top;

    /// <summary>True if a circle overlaps this rectangle.</summary>
    public bool IntersectsCircle(float cx, float cy, float radius)
    {
        // Find the point on the rectangle closest to the circle's centre,
        // then check whether that point is inside the circle.
        float closestX = Math.Clamp(cx, Left, Right);
        float closestY = Math.Clamp(cy, Top, Bottom);
        float dx = cx - closestX;
        float dy = cy - closestY;
        return dx * dx + dy * dy < radius * radius;
    }
}
