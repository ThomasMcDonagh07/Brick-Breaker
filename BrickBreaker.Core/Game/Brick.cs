namespace BrickBreaker.Core.Game;

public sealed class Brick
{
    private const float FlashDuration = 0.15f;

    public Brick(Box bounds, BrickType type, int row, int column)
    {
        Bounds = bounds;
        Type = type;
        Row = row;
        Column = column;
        MaxHits = type switch
        {
            BrickType.Strong => 2,
            BrickType.Steel => 3,
            _ => 1
        };
        HitsRemaining = MaxHits;
    }

    public Box Bounds { get; }
    public BrickType Type { get; }
    public int Row { get; }
    public int Column { get; }
    public int MaxHits { get; }
    public int HitsRemaining { get; private set; }
    public bool IsDestroyed { get; private set; }

    /// <summary>Counts down after a hit; the drawable uses it to flash the brick white.</summary>
    public float FlashTimeLeft { get; private set; }

    public bool IsBreakable => Type != BrickType.Unbreakable;

    public int Points => Type switch
    {
        BrickType.Strong => 25,
        BrickType.Steel => 50,
        BrickType.Explosive => 30,
        _ => 10
    };

    /// <summary>Applies one hit. Returns true if this hit destroyed the brick.</summary>
    public bool Hit()
    {
        FlashTimeLeft = FlashDuration;
        if (!IsBreakable || IsDestroyed) return false;

        HitsRemaining--;
        if (HitsRemaining <= 0)
        {
            IsDestroyed = true;
            return true;
        }
        return false;
    }

    /// <summary>Destroys the brick regardless of hits left (used by explosions).</summary>
    public bool ForceDestroy()
    {
        if (!IsBreakable || IsDestroyed) return false;
        HitsRemaining = 0;
        IsDestroyed = true;
        return true;
    }

    public void Update(float dt)
    {
        if (FlashTimeLeft > 0) FlashTimeLeft = MathF.Max(0, FlashTimeLeft - dt);
    }
}
