using BrickBreaker.Core.Game;

namespace BrickBreaker.Core.Models;

public enum ThemeChoice
{
    System,
    Light,
    Dark
}

public enum BrickPalette
{
    Classic,
    Neon,
    Pastel
}

/// <summary>
/// Everything on the Settings page. Saved to settings.json.
/// Every setting here changes how the game behaves or looks.
/// </summary>
public sealed class GameSettings
{
    /// <summary>Lives, ball speed, paddle width and power-up chance.</summary>
    public DifficultyLevel Difficulty { get; set; } = DifficultyLevel.Normal;

    /// <summary>Light / dark / follow the device.</summary>
    public ThemeChoice Theme { get; set; } = ThemeChoice.System;

    /// <summary>Colour scheme used for the bricks.</summary>
    public BrickPalette Palette { get; set; } = BrickPalette.Classic;

    /// <summary>Turns off particles, screen shake, ball trail and page animations.</summary>
    public bool ReducedMotion { get; set; }

    /// <summary>Vibrate on brick breaks and lost lives (phones only).</summary>
    public bool Haptics { get; set; } = true;

    /// <summary>Draw a fading trail behind the ball.</summary>
    public bool ShowBallTrail { get; set; } = true;

    /// <summary>File name (inside the app data folder) of the custom paddle image, if any.</summary>
    public string? PaddleImageFileName { get; set; }

    /// <summary>
    /// Fixes any values that could have come from a hand-edited or damaged file,
    /// e.g. "Difficulty": 42. Returns true if anything was changed.
    /// </summary>
    public bool Sanitize()
    {
        bool changed = false;
        if (!Enum.IsDefined(Difficulty)) { Difficulty = DifficultyLevel.Normal; changed = true; }
        if (!Enum.IsDefined(Theme)) { Theme = ThemeChoice.System; changed = true; }
        if (!Enum.IsDefined(Palette)) { Palette = BrickPalette.Classic; changed = true; }

        // Only allow a plain file name - never a path like "..\..\something".
        if (PaddleImageFileName is not null &&
            (PaddleImageFileName.Length == 0 ||
             PaddleImageFileName != Path.GetFileName(PaddleImageFileName)))
        {
            PaddleImageFileName = null;
            changed = true;
        }
        return changed;
    }
}
