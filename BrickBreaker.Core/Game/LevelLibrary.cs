namespace BrickBreaker.Core.Game;

/// <summary>
/// A level is described by a grid of characters, which makes layouts easy to
/// read and change:
///   .  empty
///   1  normal brick (1 hit)
///   2  strong brick (2 hits)
///   3  steel brick  (3 hits)
///   #  unbreakable brick
///   *  explosive brick
/// </summary>
public sealed record LevelDefinition(
    int Number,
    string Name,
    string[] Layout,
    float SpeedMultiplier,
    float PowerUpChance,
    float ParTimeSeconds);

public static class LevelLibrary
{
    public const int Columns = 10;

    public static IReadOnlyList<LevelDefinition> Levels { get; } = new[]
    {
        new LevelDefinition(1, "Warm Up", new[]
        {
            "1111111111",
            "1111111111",
            "1111111111",
            "1111111111",
        }, SpeedMultiplier: 1.00f, PowerUpChance: 0.12f, ParTimeSeconds: 60),

        new LevelDefinition(2, "Pyramid", new[]
        {
            "....22....",
            "...2112...",
            "..211112..",
            ".21111112.",
            "2111111112",
            "1111111111",
        }, SpeedMultiplier: 1.08f, PowerUpChance: 0.12f, ParTimeSeconds: 75),

        new LevelDefinition(3, "Chain Reaction", new[]
        {
            "2222222222",
            "1*11*11*11",
            "1111111111",
            "11*11*11*1",
            "1111111111",
            "2222222222",
        }, SpeedMultiplier: 1.16f, PowerUpChance: 0.14f, ParTimeSeconds: 80),

        new LevelDefinition(4, "Fortress", new[]
        {
            "3333333333",
            "#22222222#",
            "#21*11*12#",
            "#21111112#",
            "#22222222#",
            "###....###",
        }, SpeedMultiplier: 1.24f, PowerUpChance: 0.15f, ParTimeSeconds: 100),

        new LevelDefinition(5, "Checkmate", new[]
        {
            "3.3.3.3.3.",
            ".2*2.2*2.2",
            "1.1.1.1.1.",
            ".1.1.1.1.1",
            "2#2*2#2*2#",
            "1111111111",
            "..##..##..",
        }, SpeedMultiplier: 1.32f, PowerUpChance: 0.16f, ParTimeSeconds: 120),
    };

    public static int Count => Levels.Count;

    /// <summary>Returns the level with that number, or level 1 if the number is invalid.</summary>
    public static LevelDefinition Get(int number)
    {
        if (number < 1 || number > Levels.Count) return Levels[0];
        return Levels[number - 1];
    }

    public static BrickType? ParseCell(char c) => c switch
    {
        '1' => BrickType.Normal,
        '2' => BrickType.Strong,
        '3' => BrickType.Steel,
        '#' => BrickType.Unbreakable,
        '*' => BrickType.Explosive,
        _ => null
    };
}
