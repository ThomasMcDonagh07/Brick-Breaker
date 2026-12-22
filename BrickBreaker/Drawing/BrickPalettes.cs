using BrickBreaker.Core.Models;

namespace BrickBreaker.Drawing;

/// <summary>Brick colours for each palette setting. Each row of bricks uses the next colour.</summary>
public static class BrickPalettes
{
    private static readonly Color[] Classic =
    {
        Color.FromArgb("#FF4F81"), Color.FromArgb("#FF8A3D"), Color.FromArgb("#FFC83D"),
        Color.FromArgb("#2BC48A"), Color.FromArgb("#3DB7FF"), Color.FromArgb("#8B6CFF"),
        Color.FromArgb("#E45BD6")
    };

    private static readonly Color[] Neon =
    {
        Color.FromArgb("#FF2BD6"), Color.FromArgb("#00F0FF"), Color.FromArgb("#B6FF00"),
        Color.FromArgb("#FFEA00"), Color.FromArgb("#FF6B00"), Color.FromArgb("#7C4DFF"),
        Color.FromArgb("#00FF9C")
    };

    private static readonly Color[] Pastel =
    {
        Color.FromArgb("#F7A8C4"), Color.FromArgb("#F9C89B"), Color.FromArgb("#F6E58D"),
        Color.FromArgb("#A8E6CF"), Color.FromArgb("#A0C4FF"), Color.FromArgb("#CDB4DB"),
        Color.FromArgb("#B8E0D2")
    };

    public static IReadOnlyList<Color> Rows(BrickPalette palette) => palette switch
    {
        BrickPalette.Neon => Neon,
        BrickPalette.Pastel => Pastel,
        _ => Classic
    };

    public static Color ForRow(BrickPalette palette, int row)
    {
        var colors = Rows(palette);
        return colors[Math.Abs(row) % colors.Count];
    }

    /// <summary>Blend two colours. t = 0 gives a, t = 1 gives b.</summary>
    public static Color Mix(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new Color(
            a.Red + (b.Red - a.Red) * t,
            a.Green + (b.Green - a.Green) * t,
            a.Blue + (b.Blue - a.Blue) * t,
            a.Alpha + (b.Alpha - a.Alpha) * t);
    }
}
